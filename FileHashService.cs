using System.Security.Cryptography;
using System.Text;

namespace AdvancedFileHashComparator;

/// <summary>
/// Enumeration of supported hash algorithms.
/// </summary>
public enum HashAlgorithm
{
    SHA256,
    SHA1,
    MD5
}

/// <summary>
/// Represents a group of files with identical hashes.
/// </summary>
public class DuplicateGroup
{
    public string Hash { get; set; } = string.Empty;
    public List<string> Files { get; set; } = new();
}

/// <summary>
/// Contains the results of a directory scan operation.
/// </summary>
public class ScanResults
{
    public int TotalFilesScanned { get; set; }
    public List<DuplicateGroup> DuplicateGroups { get; set; } = new();
    public List<string> Errors { get; set; } = new();
    public int FilesDeleted { get; set; }
}

/// <summary>
/// Represents a file with its computed hash.
/// </summary>
public class FileHash
{
    public string FilePath { get; set; } = string.Empty;
    public string Hash { get; set; } = string.Empty;
    public long FileSize { get; set; }
}

/// <summary>
/// Service for computing file hashes and scanning directories for duplicates.
/// </summary>
public class FileHashService
{
    private const int BufferSize = 64 * 1024; // 64KB buffer for efficient reading
    private readonly SemaphoreSlim _semaphore;
    private int _processedFiles = 0;
    private int _totalFiles = 0;

    public FileHashService()
    {
        // Limit concurrent file operations to prevent overwhelming the system
        _semaphore = new SemaphoreSlim(Environment.ProcessorCount * 2, Environment.ProcessorCount * 2);
    }

    /// <summary>
    /// Scans a directory recursively for duplicate files using the specified hash algorithm.
    /// </summary>
    /// <param name="directoryPath">Path to the directory to scan</param>
    /// <param name="algorithm">Hash algorithm to use</param>
    /// <param name="deleteDuplicates">Whether to delete duplicate files</param>
    /// <returns>Scan results containing duplicate groups and statistics</returns>
    public async Task<ScanResults> ScanDirectoryAsync(string directoryPath, HashAlgorithm algorithm, bool deleteDuplicates = false)
    {
        var results = new ScanResults();
        var fileHashes = new List<FileHash>();
        var errors = new List<string>();

        try
        {
            // Get all files recursively
            Console.WriteLine("Discovering files...");
            var allFiles = GetAllFiles(directoryPath);
            _totalFiles = allFiles.Count;
            _processedFiles = 0;

            Console.WriteLine($"Found {_totalFiles:N0} files to process.");
            Console.WriteLine();

            // Process files in parallel with progress tracking
            var tasks = allFiles.Select(file => ProcessFileAsync(file, algorithm, errors));
            var fileHashResults = await Task.WhenAll(tasks);

            // Filter out null results (files that couldn't be processed)
            fileHashes = fileHashResults.Where(fh => fh != null).ToList()!;
            results.TotalFilesScanned = fileHashes.Count;
            results.Errors = errors;

            // Group files by hash to find duplicates
            Console.WriteLine();
            Console.WriteLine("Analyzing duplicates...");
            var duplicateGroups = GroupDuplicates(fileHashes);
            results.DuplicateGroups = duplicateGroups;

            // Delete duplicates if requested
            if (deleteDuplicates && duplicateGroups.Any())
            {
                Console.WriteLine();
                Console.WriteLine("Deleting duplicate files...");
                results.FilesDeleted = await DeleteDuplicateFilesAsync(duplicateGroups);
            }
        }
        catch (Exception ex)
        {
            errors.Add($"Fatal error during scan: {ex.Message}");
            results.Errors = errors;
        }

        return results;
    }

    /// <summary>
    /// Gets all files in a directory recursively.
    /// </summary>
    /// <param name="directoryPath">Path to the directory</param>
    /// <returns>List of all file paths</returns>
    private List<string> GetAllFiles(string directoryPath)
    {
        var files = new List<string>();
        
        try
        {
            files.AddRange(Directory.GetFiles(directoryPath, "*", SearchOption.AllDirectories));
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error accessing directory '{directoryPath}': {ex.Message}");
        }

        return files;
    }

    /// <summary>
    /// Processes a single file to compute its hash.
    /// </summary>
    /// <param name="filePath">Path to the file</param>
    /// <param name="algorithm">Hash algorithm to use</param>
    /// <param name="errors">List to collect any errors</param>
    /// <returns>FileHash object or null if processing failed</returns>
    private async Task<FileHash?> ProcessFileAsync(string filePath, HashAlgorithm algorithm, List<string> errors)
    {
        await _semaphore.WaitAsync();
        
        try
        {
            var hash = await ComputeFileHashAsync(filePath, algorithm);
            var fileInfo = new FileInfo(filePath);
            
            var result = new FileHash
            {
                FilePath = filePath,
                Hash = hash,
                FileSize = fileInfo.Length
            };

            // Update progress
            Interlocked.Increment(ref _processedFiles);
            UpdateProgress();

            return result;
        }
        catch (Exception ex)
        {
            errors.Add($"Error processing '{filePath}': {ex.Message}");
            Interlocked.Increment(ref _processedFiles);
            UpdateProgress();
            return null;
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>
    /// Computes the hash of a file using the specified algorithm.
    /// </summary>
    /// <param name="filePath">Path to the file</param>
    /// <param name="algorithm">Hash algorithm to use</param>
    /// <returns>Hexadecimal hash string</returns>
    private async Task<string> ComputeFileHashAsync(string filePath, HashAlgorithm algorithm)
    {
        using var hashAlgorithm = CreateHashAlgorithm(algorithm);
        using var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, useAsync: true);
        
        var buffer = new byte[BufferSize];
        int bytesRead;

        while ((bytesRead = await fileStream.ReadAsync(buffer, 0, BufferSize)) > 0)
        {
            hashAlgorithm.TransformBlock(buffer, 0, bytesRead, null, 0);
        }

        hashAlgorithm.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
        
        return Convert.ToHexString(hashAlgorithm.Hash!);
    }

    /// <summary>
    /// Creates a hash algorithm instance based on the specified type.
    /// </summary>
    /// <param name="algorithm">Type of hash algorithm</param>
    /// <returns>HashAlgorithm instance</returns>
    private static System.Security.Cryptography.HashAlgorithm CreateHashAlgorithm(HashAlgorithm algorithm)
    {
        return algorithm switch
        {
            HashAlgorithm.SHA256 => SHA256.Create(),
            HashAlgorithm.SHA1 => SHA1.Create(),
            HashAlgorithm.MD5 => MD5.Create(),
            _ => throw new ArgumentException($"Unsupported hash algorithm: {algorithm}")
        };
    }

    /// <summary>
    /// Groups files by their hash values to identify duplicates.
    /// </summary>
    /// <param name="fileHashes">List of files with their hashes</param>
    /// <returns>List of duplicate groups</returns>
    private List<DuplicateGroup> GroupDuplicates(List<FileHash> fileHashes)
    {
        var groups = fileHashes
            .GroupBy(fh => fh.Hash)
            .Where(g => g.Count() > 1)
            .Select(g => new DuplicateGroup
            {
                Hash = g.Key,
                Files = g.Select(fh => fh.FilePath).OrderBy(f => f).ToList()
            })
            .OrderBy(g => g.Hash)
            .ToList();

        return groups;
    }

    /// <summary>
    /// Deletes duplicate files, keeping only the first file in each group.
    /// </summary>
    /// <param name="duplicateGroups">Groups of duplicate files</param>
    /// <returns>Number of files deleted</returns>
    private Task<int> DeleteDuplicateFilesAsync(List<DuplicateGroup> duplicateGroups)
    {
        int deletedCount = 0;

        foreach (var group in duplicateGroups)
        {
            // Keep the first file, delete the rest
            var filesToDelete = group.Files.Skip(1).ToList();
            
            foreach (var filePath in filesToDelete)
            {
                try
                {
                    File.Delete(filePath);
                    deletedCount++;
                    Console.WriteLine($"Deleted: {filePath}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Failed to delete '{filePath}': {ex.Message}");
                }
            }
        }

        return Task.FromResult(deletedCount);
    }

    /// <summary>
    /// Updates the progress display in the console.
    /// </summary>
    private void UpdateProgress()
    {
        if (_totalFiles == 0) return;

        var percentage = (double)_processedFiles / _totalFiles * 100;
        var progressBar = CreateProgressBar(percentage, 50);
        
        Console.Write($"\rProcessing: {progressBar} {percentage:F1}% ({_processedFiles:N0}/{_totalFiles:N0})");
        
        if (_processedFiles == _totalFiles)
        {
            Console.WriteLine(); // Move to next line when complete
        }
    }

    /// <summary>
    /// Creates a visual progress bar string.
    /// </summary>
    /// <param name="percentage">Current percentage (0-100)</param>
    /// <param name="width">Width of the progress bar</param>
    /// <returns>Progress bar string</returns>
    private static string CreateProgressBar(double percentage, int width)
    {
        var filled = (int)(percentage / 100 * width);
        var empty = width - filled;
        
        return $"[{new string('█', filled)}{new string('░', empty)}]";
    }

    /// <summary>
    /// Disposes of resources used by the service.
    /// </summary>
    public void Dispose()
    {
        _semaphore?.Dispose();
    }
}
