# Advanced file hash comparator

A high-performance C# console application that scans directories for duplicate files using various hash algorithms.

## Features

- Recursively scans directories and subdirectories
- Supports multiple hash algorithms (SHA256, SHA1, MD5)
- Asynchronous file processing for better performance
- Memory-efficient streaming for large files
- Real-time progress tracking with visual progress bar
- Groups and displays duplicate files
- Exports results to JSON format
- Optional duplicate file deletion
- Comprehensive error handling and statistics

## Requirements

- .NET 8.0 or later

## Usage

```bash
# Basic scan with SHA256 (default)
dotnet run "C:\MyFolder"

# Scan with specific algorithm
dotnet run "C:\MyFolder" sha1
dotnet run "C:\MyFolder" md5

# Scan and delete duplicates (keeps one copy)
dotnet run "C:\MyFolder" sha256 --delete-duplicates
```

## Command line arguments

- `directory` - Path to the directory to scan (required)
- `algorithm` - Hash algorithm: sha256, sha1, or md5 (optional, defaults to sha256)
- `--delete-duplicates` - Delete duplicate files, keeping one copy (optional)

## Output

The application displays:
- Real-time progress during scanning
- Summary statistics (total files, time taken, duplicates found)
- List of duplicate file groups
- Exports results to `duplicates.json` in the working directory

## Building

```bash
dotnet build
```

## Examples

```bash
# Scan Documents folder with SHA1
dotnet run "C:\Users\Username\Documents" sha1

# Scan Downloads folder and delete duplicates
dotnet run "C:\Users\Username\Downloads" --delete-duplicates
```
