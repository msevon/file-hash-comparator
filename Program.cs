using System.Diagnostics;
using System.Text.Json;

namespace AdvancedFileHashComparator;

/// <summary>
/// Main entry point for the Advanced File Hash Comparator application.
/// Scans directories for duplicate files using various hash algorithms.
/// </summary>
class Program
{
    private static readonly Dictionary<string, HashAlgorithm> SupportedAlgorithms = new()
    {
        ["sha256"] = HashAlgorithm.SHA256,
        ["sha1"] = HashAlgorithm.SHA1,
        ["md5"] = HashAlgorithm.MD5
    };

    /// <summary>
    /// Main entry point of the application.
    /// </summary>
    /// <param name="args">Command line arguments: [directory] [algorithm] [--delete-duplicates]</param>
    static async Task<int> Main(string[] args)
    {
        try
        {
            // Parse command line arguments
            var (directory, algorithm, deleteDuplicates) = ParseArguments(args);
            
            if (string.IsNullOrEmpty(directory))
            {
                ShowUsage();
                return 1;
            }

            if (!Directory.Exists(directory))
            {
                Console.WriteLine($"Error: Directory '{directory}' does not exist.");
                return 1;
            }

            Console.WriteLine($"Advanced File Hash Comparator");
            Console.WriteLine($"Directory: {directory}");
            Console.WriteLine($"Algorithm: {algorithm}");
            Console.WriteLine($"Delete duplicates: {(deleteDuplicates ? "Yes" : "No")}");
            Console.WriteLine(new string('-', 50));

            // Start the scanning process
            var stopwatch = Stopwatch.StartNew();
            var scanner = new FileHashService();
            var results = await scanner.ScanDirectoryAsync(directory, algorithm, deleteDuplicates);
            stopwatch.Stop();

            // Display results
            DisplayResults(results, stopwatch.Elapsed);

            // Export to JSON if duplicates found
            if (results.DuplicateGroups.Any())
            {
                await ExportToJsonAsync(results);
            }

            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Fatal error: {ex.Message}");
            return 1;
        }
    }

    /// <summary>
    /// Parses command line arguments and returns the configuration.
    /// </summary>
    /// <param name="args">Command line arguments</param>
    /// <returns>Tuple containing directory path, hash algorithm, and delete flag</returns>
    private static (string directory, HashAlgorithm algorithm, bool deleteDuplicates) ParseArguments(string[] args)
    {
        string directory = string.Empty;
        HashAlgorithm algorithm = HashAlgorithm.SHA256; // Default
        bool deleteDuplicates = false;

        for (int i = 0; i < args.Length; i++)
        {
            var arg = args[i].ToLowerInvariant();

            if (arg == "--delete-duplicates")
            {
                deleteDuplicates = true;
            }
            else if (SupportedAlgorithms.ContainsKey(arg))
            {
                algorithm = SupportedAlgorithms[arg];
            }
            else if (string.IsNullOrEmpty(directory) && !arg.StartsWith("--"))
            {
                directory = args[i]; // Preserve original case for directory path
            }
        }

        return (directory, algorithm, deleteDuplicates);
    }

    /// <summary>
    /// Displays usage information for the application.
    /// </summary>
    private static void ShowUsage()
    {
        Console.WriteLine("Advanced File Hash Comparator");
        Console.WriteLine();
        Console.WriteLine("Usage: AdvancedFileHashComparator.exe <directory> [algorithm] [--delete-duplicates]");
        Console.WriteLine();
        Console.WriteLine("Arguments:");
        Console.WriteLine("  directory           Path to the directory to scan");
        Console.WriteLine("  algorithm           Hash algorithm to use (sha256, sha1, md5) [default: sha256]");
        Console.WriteLine("  --delete-duplicates Delete duplicate files (keeps one copy)");
        Console.WriteLine();
        Console.WriteLine("Examples:");
        Console.WriteLine("  AdvancedFileHashComparator.exe \"C:\\MyFolder\"");
        Console.WriteLine("  AdvancedFileHashComparator.exe \"C:\\MyFolder\" sha1");
        Console.WriteLine("  AdvancedFileHashComparator.exe \"C:\\MyFolder\" md5 --delete-duplicates");
    }

    /// <summary>
    /// Displays the scanning results and statistics.
    /// </summary>
    /// <param name="results">The scanning results</param>
    /// <param name="elapsed">Time taken for the scan</param>
    private static void DisplayResults(ScanResults results, TimeSpan elapsed)
    {
        Console.WriteLine();
        Console.WriteLine("=== SCAN RESULTS ===");
        Console.WriteLine($"Total files scanned: {results.TotalFilesScanned:N0}");
        Console.WriteLine($"Time taken: {elapsed.TotalSeconds:F2} seconds");
        Console.WriteLine($"Duplicate groups found: {results.DuplicateGroups.Count:N0}");
        Console.WriteLine($"Total duplicate files: {results.DuplicateGroups.Sum(g => g.Files.Count - 1):N0}");
        Console.WriteLine($"Files deleted: {results.FilesDeleted:N0}");

        if (results.Errors.Any())
        {
            Console.WriteLine($"Errors encountered: {results.Errors.Count:N0}");
            Console.WriteLine();
            Console.WriteLine("Errors:");
            foreach (var error in results.Errors.Take(10)) // Show first 10 errors
            {
                Console.WriteLine($"  - {error}");
            }
            if (results.Errors.Count > 10)
            {
                Console.WriteLine($"  ... and {results.Errors.Count - 10} more errors");
            }
        }

        if (results.DuplicateGroups.Any())
        {
            Console.WriteLine();
            Console.WriteLine("=== DUPLICATE GROUPS ===");
            foreach (var group in results.DuplicateGroups)
            {
                Console.WriteLine($"Hash: {group.Hash}");
                Console.WriteLine($"Files ({group.Files.Count}):");
                foreach (var file in group.Files)
                {
                    Console.WriteLine($"  - {file}");
                }
                Console.WriteLine();
            }
        }
    }

    /// <summary>
    /// Exports the duplicate groups to a JSON file.
    /// </summary>
    /// <param name="results">The scanning results</param>
    private static async Task ExportToJsonAsync(ScanResults results)
    {
        try
        {
            var exportData = new
            {
                ScanDate = DateTime.UtcNow,
                TotalFilesScanned = results.TotalFilesScanned,
                DuplicateGroupsCount = results.DuplicateGroups.Count,
                DuplicateGroups = results.DuplicateGroups.Select(g => new
                {
                    Hash = g.Hash,
                    FileCount = g.Files.Count,
                    Files = g.Files
                })
            };

            var json = JsonSerializer.Serialize(exportData, new JsonSerializerOptions
            {
                WriteIndented = true
            });

            var fileName = "duplicates.json";
            await File.WriteAllTextAsync(fileName, json);
            Console.WriteLine($"Results exported to: {fileName}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Warning: Could not export to JSON: {ex.Message}");
        }
    }
}
