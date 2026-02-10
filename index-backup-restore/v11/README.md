# Azure Search Backup & Restore Tool with Blob Metadata Comparison

This tool provides two main features:
1. **Backup & Restore**: Extract data from an Azure Search index using cursor-based pagination and restore it to another index
2. **Metadata Comparison**: Compare blob metadata from an Azure Blob Storage container with documents in an Azure Search index

## Features

### Backup & Restore (Original Feature)
- **Cursor-based pagination**: Handles indexes with 7M+ documents without skip limit issues
- **Schema backup**: Saves index schema to JSON
- **Document export**: Exports all documents to JSON files in batches
- **Index recreation**: Creates target index from backed-up schema
- **Document import**: Imports documents back into the target index
- **Validation**: Verifies document counts match between source and target

### Metadata Comparison (New Feature - Enhanced)
- **Blob metadata extraction**: Retrieves all metadata from blobs in an Azure container
  - Blob name, size, content type
  - Created date, last modified date
  - Custom metadata properties
  - ETag
- **Search index document retrieval**: Fetches all documents from a search index
- **Field-by-field comparison**: Compares blob metadata fields against index document fields
- **Enhanced Mismatch Detection** (NEW):
  - **Metadata fields NOT in index**: Blob properties missing from search index
  - **Index fields NOT in metadata**: Index fields not in blob metadata (enrichments, computed fields)
  - **Field value mismatches**: Fields in both systems with different values
- **Flexible matching**: Matches documents by a specified identifier field
- **Detailed reporting**: Generates summary and detailed comparison reports with categorized mismatches
- **Type-aware comparison**: Handles different data types with intelligent matching
  - Numeric comparison
  - Date comparison (with 1-second tolerance)
  - String comparison (case-insensitive)

## Project Structure

```
AzureSearchBackupRestoreIndex/
├── Program.cs                          # Main entry point with menu system
├── AzureSearchHelper.cs               # HTTP helper for Azure Search REST API
├── appsettings.json                  # Configuration file
│
├── Models/
│   ├── BlobMetadata.cs               # Blob metadata model
│   └── ComparisonResult.cs           # Comparison result models
│
└── Services/
    ├── BlobStorageService.cs         # Azure Blob Storage operations
    ├── MetadataComparatorService.cs  # Comparison logic
    └── ComparisonReportService.cs    # Report generation and display
```

## Configuration

Update `appsettings.json` with your Azure credentials:

```json
{
  "SourceSearchServiceName": "your-source-search-service",
  "SourceAdminKey": "your-source-admin-key",
  "SourceIndexName": "your-source-index",
  "TargetSearchServiceName": "your-target-search-service",
  "TargetAdminKey": "your-target-admin-key",
  "TargetIndexName": "your-target-index",
  "BackupDirectory": "c:\\path\\to\\backup\\directory",
  
  "BlobStorageConnectionString": "DefaultEndpointsProtocol=https;AccountName=...",
  "BlobContainerName": "your-container-name",
  "ComparisonIndexName": "index-to-compare-with",
  "ComparisonIndexIdentifierField": "field_name_matching_blob_name",
  "ComparisonReportPath": "c:\\path\\to\\report.txt"
}
```

### Configuration Details

**Backup & Restore Settings:**
- `SourceSearchServiceName`: Name of the source Azure Search service
- `SourceAdminKey`: Admin key for the source service
- `SourceIndexName`: Name of the index to back up
- `TargetSearchServiceName`: Name of the target Azure Search service
- `TargetAdminKey`: Admin key for the target service
- `TargetIndexName`: Name of the index to restore to
- `BackupDirectory`: Local directory to store backup files

**Metadata Comparison Settings:**
- `BlobStorageConnectionString`: Connection string for your blob storage account
- `BlobContainerName`: Name of the container to scan for blobs
- `ComparisonIndexName`: Name of the search index containing documents
- `ComparisonIndexIdentifierField`: The field in the index that matches blob names (e.g., "fileName" or "id")
- `ComparisonReportPath`: Output path for detailed comparison report (optional)

## Usage

### Running the Tool

```bash
dotnet run
```

This launches an interactive menu with options:

```
═══════════════════════════════════════════════════════════════
║ MAIN MENU                                                  ║
═══════════════════════════════════════════════════════════════

  1. Backup & Restore Index
  2. Compare Blob Metadata with Search Index
  3. Exit

Select option (1-3):
```

### Option 1: Backup & Restore Index

This option performs a three-phase operation:

#### Phase 1: Index Backup
- Cleans up old backup files
- Retrieves and saves index schema
- Detects the key field for cursor-based pagination
- Exports all documents using cursor-based pagination
- Creates JSON backup files in the backup directory

#### Phase 2: Index Restore
- Deletes the target index (with confirmation)
- Creates target index from backed-up schema
- Imports documents from JSON files
- Cleans up backup files
- Waits for indexing to complete

#### Phase 3: Validation
- Compares document counts between source and target
- Reports success or mismatches

### Option 2: Compare Blob Metadata with Search Index

This option analyzes how well your blob metadata matches your search index:

1. **Retrieves blob metadata** from the specified container
2. **Fetches index documents** from the search index
3. **Compares each blob** with its corresponding index document
4. **Generates reports** showing:
   - Full matches (all fields match)
   - Partial matches (some field differences)
   - Missing from index (blobs not found in index)
   - Comparison errors

### Output

#### Summary Report
```
════════════════════════════════════════════════════════════
║ METADATA COMPARISON RESULTS                                ║
════════════════════════════════════════════════════════════

  OVERVIEW:
  • Total blobs:        1,234
  • Total documents:    1,234
  • Comparison time:    00:01:23

  RESULTS:
  • Full matches:       1,000 (81.1%)
  • Partial matches:    200 (16.2%)
  • Missing in index:   34 (2.8%)
  • Errors:             0
```

#### Detailed Report with Mismatch Categories
```
Blob: document_001.pdf
  Status: PartialMatch
  
  Metadata fields NOT in index:
    - Custom_Author: John Doe
    - Department: Engineering
  
  Index fields NOT in metadata:
    - Sentiment: positive
    - KeyPhrases: ["document", "report"]
  
  Field value mismatches:
    - Size: Metadata (1024000) vs Index (1024512)
    - LastModified: Metadata (2024-01-15T10:30:00Z) vs Index (2024-01-15T10:31:00Z)
```

If `ComparisonReportPath` is configured, a detailed report is generated containing:
- Each blob's name and comparison status
- Categorized field mismatches:
  1. **Metadata fields NOT in index**: Blob properties not captured in search index
  2. **Index fields NOT in metadata**: Index fields not in blob metadata (enrichments, computed)
  3. **Field value mismatches**: Fields in both systems with different values
- Specific values for comparison

See **[MISMATCH_CATEGORIES.md](MISMATCH_CATEGORIES.md)** for detailed explanation of mismatch types and how to interpret them.

## Service Classes

### BlobStorageService
Handles Azure Blob Storage operations:
- `GetAllBlobMetadataAsync()`: Retrieves all blobs with metadata
- `GetBlobMetadataAsync(string blobName)`: Gets metadata for a specific blob
- `GetBlobCountAsync()`: Returns total blob count

### MetadataComparatorService
Performs metadata comparison:
- `CompareMetadataWithIndexAsync(string identifierFieldName, List<string> fieldsToCompare)`: Main comparison method
- Handles type-aware value matching (numeric, date, string)
- Returns a ComparisonSummary with detailed results

### ComparisonReportService
Generates reports:
- `PrintComparisonSummary(ComparisonSummary summary)`: Displays summary to console
- `PrintDetailedReport(ComparisonSummary summary, string outputPath)`: Generates detailed text report

## Comparison Result Model

```csharp
public enum ComparisonStatus
{
    FullMatch,           // All fields match
    PartialMatch,        // Some fields differ
    MissingInIndex,      // Blob not found in index
    Error                // Comparison error
}

public class ComparisonResult
{
    public string BlobName { get; set; }
    public string IndexDocumentId { get; set; }
    public ComparisonStatus Status { get; set; }
    public List<FieldMismatch> Mismatches { get; set; }
    public string ErrorMessage { get; set; }
}

public class FieldMismatch
{
    public string FieldName { get; set; }
    public object BlobValue { get; set; }
    public object IndexValue { get; set; }
}
```

## Requirements

- .NET 8.0 or later
- Azure Search Service (modern SDK)
- Azure Blob Storage Account
- Read access to source index, write access to target index
- Read access to blob storage container

## NuGet Packages

- `Azure.Search.Documents` (v11.5.1+)
- `Azure.Storage.Blobs` (v12.18.0+)
- `Microsoft.Extensions.Configuration` (v8.0.0+)
- `Microsoft.Extensions.Configuration.Json` (v8.0.0+)
- `Newtonsoft.Json` (v13.0.3+)

## Error Handling

The tool includes comprehensive error handling:
- Configuration validation on startup
- Graceful handling of missing indexes (404 errors)
- Detailed error messages for all operations
- Retry logic for transient failures

## Performance Considerations

- **Cursor-based pagination**: Efficiently handles large indexes without skip limit issues
- **Batch processing**: Documents exported/imported in batches for memory efficiency
- **Parallel blob metadata retrieval**: Async operations for fast metadata collection
- **Streaming JSON parsing**: Large JSON files processed without loading entirely into memory

## Troubleshooting

### "Index does not exist" error
The target index doesn't exist yet. Run Backup & Restore Phase 1 first, or check the index name.

### "Connection string invalid"
Verify your blob storage connection string in `appsettings.json`. Format should be:
```
DefaultEndpointsProtocol=https;AccountName=<name>;AccountKey=<key>;EndpointSuffix=core.windows.net
```

### Comparison shows many "Missing in index"
This suggests blobs in storage that don't have corresponding documents in the search index. Common causes:
- The `ComparisonIndexIdentifierField` doesn't match blob names
- Documents haven't been indexed yet
- Documents were deleted from the index

### Performance is slow
- For large indexes (7M+), cursor-based pagination is used automatically
- Reduce batch size if memory is constrained
- Check network connectivity to Azure services

## License

This tool is provided as-is for managing Azure Search indexes and blob metadata.
