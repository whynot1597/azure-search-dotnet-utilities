// This is a prototype tool that allows for extraction of data from a search index
// Uses cursor-based pagination to handle indexes with 7M+ documents without skip limit issues
// Includes batched metadata comparison for efficient processing of millions of blobs

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Azure;
using Azure.Search.Documents;
using Azure.Search.Documents.Indexes;
using Azure.Search.Documents.Models;
using Microsoft.Extensions.Configuration;
using AzureSearchBackupRestoreIndex.Services;

namespace AzureSearchBackupRestoreIndex;

class Program
{
    private static string SourceSearchServiceName = null!;
    private static string SourceAdminKey = null!;
    private static string SourceIndexName = null!;
    private static string TargetSearchServiceName = null!;
    private static string TargetAdminKey = null!;
    private static string TargetIndexName = null!;
    private static string BackupDirectory = null!;
    
    private static string BlobStorageConnectionString = null!;
    private static string BlobContainerName = null!;
    private static string ComparisonIndexName = null!;
    private static string ComparisonIndexIdentifierField = null!;
    private static string? ComparisonReportPath;
    private static int ComparisonBatchSize;

    private static SearchIndexClient SourceIndexClient = null!;
    private static SearchClient SourceSearchClient = null!;
    private static SearchIndexClient TargetIndexClient = null!;
    private static SearchClient TargetSearchClient = null!;
    private static SearchIndexClient ComparisonIndexClient = null!;
    private static SearchClient ComparisonSearchClient = null!;

    private static int MaxBatchSize = 1000;        // Documents per batch using cursor-based pagination

    static void Main()
    {
        var overallTimer = System.Diagnostics.Stopwatch.StartNew();
        
        Console.WriteLine("\n╔════════════════════════════════════════════════════════════╗");
        Console.WriteLine("║     Azure Search Backup & Restore Tool                     ║");
        Console.WriteLine("║     Using Cursor-Based Pagination (No Skip Limit)          ║");
        Console.WriteLine("║     Batched Metadata Comparison for Large Datasets         ║");
        Console.WriteLine("╚════════════════════════════════════════════════════════════╝");

        ConfigurationSetup();

        while (true)
        {
            Console.WriteLine("\n╔════════════════════════════════════════════════════════════╗");
            Console.WriteLine("║ MAIN MENU                                                  ║");
            Console.WriteLine("╚════════════════════════════════════════════════════════════╝");
            Console.WriteLine("\n  1. Backup & Restore Index");
            Console.WriteLine("  2. Compare Blob Metadata with Search Index (Batched)");
            Console.WriteLine("  3. Exit\n");
            Console.Write("  Select option (1-3): ");
            
            string? choice = Console.ReadLine();
            
            switch (choice)
            {
                case "1":
                    RunBackupAndRestore();
                    break;
                case "2":
                    RunMetadataComparison().Wait();
                    break;
                case "3":
                    Console.WriteLine("\nExiting application...");
                    return;
                default:
                    Console.WriteLine("\n  ✗ Invalid selection. Please try again.");
                    break;
            }
        }
    }

    static void RunBackupAndRestore()
    {
        Console.WriteLine("\n╔════════════════════════════════════════════════════════════╗");
        Console.WriteLine("║ PHASE 1: INDEX BACKUP                                      ║");
        Console.WriteLine("╚════════════════════════════════════════════════════════════╝");
        
        if (!PromptForContinuation("Ready to start backup?"))
        {
            Console.WriteLine("Backup cancelled by user.");
            return;
        }
        
        var backupTimer = System.Diagnostics.Stopwatch.StartNew();
        BackupIndexAndDocuments();
        backupTimer.Stop();
        Console.WriteLine($"\n ⏱ Backup phase completed in {backupTimer.Elapsed:hh\\:mm\\:ss}");

        Console.WriteLine("\n╔════════════════════════════════════════════════════════════╗");
        Console.WriteLine("║ PHASE 2: INDEX RESTORE                                     ║");
        Console.WriteLine("╚════════════════════════════════════════════════════════════╝");
        
        if (!PromptForContinuation("Ready to start restore? This will DELETE the target index!"))
        {
            Console.WriteLine("Restore cancelled by user.");
            return;
        }
        
        var restoreTimer = System.Diagnostics.Stopwatch.StartNew();
        
        Console.WriteLine("\n  [2.1] Deleting target index...");
        DeleteIndex();
        
        Console.WriteLine("\n  [2.1.5] Waiting for index deletion to complete...");
        Console.WriteLine("  Pausing for 3 seconds to ensure deletion is processed...");
        System.Threading.Thread.Sleep(3000);
        Console.WriteLine("  ✓ Resuming...\n");
        
        Console.WriteLine("  [2.2] Creating target index...");
        CreateTargetIndex();
        
        Console.WriteLine("\n  [2.3] Importing documents...");
        ImportFromJSON().Wait();
        
        Console.WriteLine("\n  [2.4] Cleaning up backup files...");
        CleanupBackupFiles();
        
        Console.WriteLine("\n  [2.5] Waiting for indexing...");
        Console.WriteLine("  Waiting 10 seconds for target to index content...");
        System.Threading.Thread.Sleep(10000);

        Console.WriteLine("\n╔════════════════════════════════════════════════════════════╗");
        Console.WriteLine("║ PHASE 3: VALIDATION                                        ║");
        Console.WriteLine("╚════════════════════════════════════════════════════════════╝");
        
        if (!PromptForContinuation("Ready to validate document counts?"))
        {
            Console.WriteLine("Validation cancelled by user.");
            return;
        }

        // Validate all content is in target index
        int sourceCount = GetCurrentDocCount(SourceSearchClient);
        int targetCount = GetCurrentDocCount(TargetSearchClient);
        
        Console.WriteLine("\n  Comparing document counts...");
        Console.WriteLine("  • Source index: {0:N0} documents", sourceCount);
        Console.WriteLine("  • Target index: {0:N0} documents\n", targetCount);

        if (sourceCount == targetCount && sourceCount > 0)
        {
            Console.WriteLine("  ✓ SUCCESS! All documents transferred correctly.");
            Console.WriteLine($"  ✓ Total documents: {sourceCount:N0}");
        }
        else if (sourceCount == 0 && targetCount == 0)
        {
            Console.WriteLine("  ⚠ WARNING: Both indexes are empty!");
        }
        else
        {
            Console.WriteLine($"  ✗ ERROR: Document count mismatch!");
            Console.WriteLine($"    Expected: {sourceCount:N0}, Got: {targetCount:N0}");
            Console.WriteLine($"    Difference: {Math.Abs(sourceCount - targetCount):N0} documents");
        }

        restoreTimer.Stop();
        Console.WriteLine($"\n╔════════════════════════════════════════════════════════════╗");
        Console.WriteLine($"║ BACKUP & RESTORE TIME: {restoreTimer.Elapsed:hh\\:mm\\:ss}");
        Console.WriteLine($"╚════════════════════════════════════════════════════════════╝");

        Console.WriteLine("\nPress any key to continue...");
        Console.ReadLine();
    }

    static async Task RunMetadataComparison()
    {
        try
        {
            Console.WriteLine("\n╔════════════════════════════════════════════════════════════╗");
            Console.WriteLine("║ BATCHED BLOB METADATA vs SEARCH INDEX COMPARISON           ║");
            Console.WriteLine("║ (Memory-efficient processing for millions of documents)    ║");
            Console.WriteLine("╚════════════════════════════════════════════════════════════╝");

            if (!PromptForContinuation("Ready to compare blob metadata with search index?"))
            {
                Console.WriteLine("Comparison cancelled by user.");
                return;
            }

            Console.WriteLine("\n  [1/3] Initializing blob storage service...");
            var blobStorageService = new BlobStorageService(BlobStorageConnectionString, BlobContainerName);
            Console.WriteLine("  ✓ Blob storage service initialized");

            Console.WriteLine("\n  [2/3] Initializing metadata comparator...");
            var comparator = new MetadataComparatorService(blobStorageService, ComparisonSearchClient);
            Console.WriteLine("  ✓ Metadata comparator initialized");
            Console.WriteLine("      Batch size: {0:N0} blobs per batch", ComparisonBatchSize);

            Console.WriteLine("\n  [3/3] Starting batched metadata comparison...");
            var summary = await comparator.CompareMetadataWithIndexAsync(
                ComparisonIndexIdentifierField, 
                ComparisonBatchSize);

            var reportService = new ComparisonReportService();
            reportService.PrintComparisonSummary(summary);

            if (!string.IsNullOrEmpty(ComparisonReportPath))
            {
                Console.WriteLine("\n  Generating detailed report...");
                reportService.PrintDetailedReport(summary, ComparisonReportPath);
            }

            Console.WriteLine("\n  ✓ Comparison complete. Press any key to continue...");
            Console.ReadLine();
        }
        catch (Exception ex)
        {
            Console.WriteLine("\n  ✗ Comparison failed: {0}", ex.Message);
            Console.WriteLine("\n  Press any key to continue...");
            Console.ReadLine();
        }
    }

    static void ConfigurationSetup()
    {
        Console.WriteLine("\n[ConfigurationSetup] → Reading configuration from appsettings.json");
        
        try
        {
            IConfigurationBuilder builder = new ConfigurationBuilder().AddJsonFile("appsettings.json");
            IConfigurationRoot configuration = builder.Build();

            SourceSearchServiceName = configuration["SourceSearchServiceName"] ?? throw new InvalidOperationException("SourceSearchServiceName is required in configuration");
            SourceAdminKey = configuration["SourceAdminKey"] ?? throw new InvalidOperationException("SourceAdminKey is required in configuration");
            SourceIndexName = configuration["SourceIndexName"] ?? throw new InvalidOperationException("SourceIndexName is required in configuration");
            TargetSearchServiceName = configuration["TargetSearchServiceName"] ?? throw new InvalidOperationException("TargetSearchServiceName is required in configuration");
            TargetAdminKey = configuration["TargetAdminKey"] ?? throw new InvalidOperationException("TargetAdminKey is required in configuration");
            TargetIndexName = configuration["TargetIndexName"] ?? throw new InvalidOperationException("TargetIndexName is required in configuration");
            BackupDirectory = configuration["BackupDirectory"] ?? throw new InvalidOperationException("BackupDirectory is required in configuration");
            
            BlobStorageConnectionString = configuration["BlobStorageConnectionString"] ?? throw new InvalidOperationException("BlobStorageConnectionString is required in configuration");
            BlobContainerName = configuration["BlobContainerName"] ?? throw new InvalidOperationException("BlobContainerName is required in configuration");
            ComparisonIndexName = configuration["ComparisonIndexName"] ?? throw new InvalidOperationException("ComparisonIndexName is required in configuration");
            ComparisonIndexIdentifierField = configuration["ComparisonIndexIdentifierField"] ?? throw new InvalidOperationException("ComparisonIndexIdentifierField is required in configuration");
            ComparisonReportPath = configuration["ComparisonReportPath"];
            
            // Default batch size for blob metadata comparison (can be overridden in config)
            if (!int.TryParse(configuration["ComparisonBatchSize"], out ComparisonBatchSize))
            {
                ComparisonBatchSize = 100; // Default: 100 blobs per batch
            }

            Console.WriteLine("  ✓ Configuration loaded successfully");
            Console.WriteLine("\nCONFIGURATION:");
            Console.WriteLine("  Source service: {0}", SourceSearchServiceName);
            Console.WriteLine("  Source index:   {0}", SourceIndexName);
            Console.WriteLine("  Target service: {0}", TargetSearchServiceName);
            Console.WriteLine("  Target index:   {0}", TargetIndexName);
            Console.WriteLine("  Backup path:    {0}", BackupDirectory);
            Console.WriteLine("  Comparison index: {0}", ComparisonIndexName);
            Console.WriteLine("  Blob container: {0}", BlobContainerName);
            Console.WriteLine("  Batch size: {0:N0} blobs per batch", ComparisonBatchSize);
            
            if (!PromptForContinuation("Does this configuration look correct?"))
            {
                Console.WriteLine("Configuration rejected by user. Exiting.");
                Environment.Exit(0);
            }

            Console.WriteLine("\n[ConfigurationSetup] → Initializing Azure Search clients...");
            SourceIndexClient = new SearchIndexClient(new Uri("https://" + SourceSearchServiceName + ".search.windows.net"), new AzureKeyCredential(SourceAdminKey));
            SourceSearchClient = SourceIndexClient.GetSearchClient(SourceIndexName);
            Console.WriteLine("  ✓ Source client initialized");

            TargetIndexClient = new SearchIndexClient(new Uri($"https://" + TargetSearchServiceName + ".search.windows.net"), new AzureKeyCredential(TargetAdminKey));
            TargetSearchClient = TargetIndexClient.GetSearchClient(TargetIndexName);
            Console.WriteLine("  ✓ Target client initialized");

            ComparisonIndexClient = new SearchIndexClient(new Uri($"https://" + SourceSearchServiceName + ".search.windows.net"), new AzureKeyCredential(SourceAdminKey));
            ComparisonSearchClient = ComparisonIndexClient.GetSearchClient(ComparisonIndexName);
            Console.WriteLine("  ✓ Comparison client initialized");

            Console.WriteLine("[ConfigurationSetup] ← Complete\n");
        }
        catch (Exception ex)
        {
            Console.WriteLine("  ✗ Configuration error: {0}", ex.Message);
            throw;
        }
    }

    static void BackupIndexAndDocuments()
    {
        Console.WriteLine("\n[BackupIndexAndDocuments] → Starting backup process");
        
        try
        {
            Console.WriteLine("  [1.0] Cleaning up old backup files");
            CleanupOldBackupFiles();

            string schemaPath = Path.Combine(BackupDirectory, SourceIndexName + ".schema");
            Console.WriteLine("\n  [1.1] Retrieving and saving index schema");
            Console.WriteLine("        Destination: {0}", schemaPath);
            
            string schemaContent = GetIndexSchema();
            File.WriteAllText(schemaPath, schemaContent);
            Console.WriteLine("  ✓ Schema backed up successfully");

            Console.WriteLine("\n  [1.2] Detecting key field for cursor pagination");
            string? idFieldName = GetIDFieldName();
            if (string.IsNullOrEmpty(idFieldName))
            {
                Console.WriteLine("  ✗ Error: Could not find key field in index schema");
                return;
            }
            Console.WriteLine("  ✓ Key field detected: {0}", idFieldName);

            Console.WriteLine("\n  [1.3] Counting total documents");
            int totalDocuments = GetCurrentDocCount(SourceSearchClient);
            Console.WriteLine("  ✓ Total documents: {0:N0}", totalDocuments);

            if (totalDocuments == 0)
            {
                Console.WriteLine("  ⚠ Warning: Index contains no documents");
                return;
            }

            Console.WriteLine("\n  [1.4] Starting document export with cursor-based pagination");
            Console.WriteLine("        Batch size: {0:N0} documents", MaxBatchSize);
            Console.WriteLine("        Method: OData filtering on '{0}' field", idFieldName);
            
            WriteIndexDocumentsWithCursor(idFieldName);

            Console.WriteLine("\n  [1.5] Verifying backup files");
            string[] backupFiles = Directory.GetFiles(BackupDirectory, SourceIndexName + "_*.json");
            Console.WriteLine("  ✓ Created {0} backup file(s)", backupFiles.Length);
            
            long totalBytes = backupFiles.Sum(f => new FileInfo(f).Length);
            Console.WriteLine("  ✓ Total backup size: {0:N0} bytes ({1:F2} MB)", totalBytes, totalBytes / (1024.0 * 1024.0));

            Console.WriteLine("\n[BackupIndexAndDocuments] ← Complete");
        }
        catch (Exception ex)
        {
            Console.WriteLine("\n  ✗ Backup failed: {0}", ex.Message);
            throw;
        }
    }

    static void WriteIndexDocumentsWithCursor(string idFieldName)
    {
        Console.WriteLine("\n[WriteIndexDocumentsWithCursor] → Starting cursor-based export");
        
        string? lastId = null;
        int batchNumber = 1;
        int totalExported = 0;
        var batchTimer = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            while (true)
            {
                var currentBatchTimer = System.Diagnostics.Stopwatch.StartNew();
                Console.WriteLine("\n   Batch {0}:", batchNumber);
                Console.WriteLine("     • Cursor position: {0}", lastId ?? "(beginning)");

                string? filter = string.IsNullOrEmpty(lastId) ? null : $"{idFieldName} gt '{EscapeFilterValue(lastId)}'";

                SearchOptions options = new SearchOptions()
                {
                    SearchMode = SearchMode.All,
                    Size = MaxBatchSize,
                    Filter = filter
                };

                options.OrderBy.Add(idFieldName);

                SearchResults<SearchDocument> response = SourceSearchClient.Search<SearchDocument>("*", options);
                var results = response.GetResults().ToList();

                if (results.Count == 0)
                {
                    Console.WriteLine("     • Status: End of documents reached");
                    break;
                }

                string fileName = Path.Combine(BackupDirectory, $"{SourceIndexName}_{batchNumber}.json");
                Console.WriteLine("     • Documents retrieved: {0:N0}", results.Count);
                Console.WriteLine("     • Destination: {0}", Path.GetFileName(fileName));

                ExportDocumentBatch(results, fileName);
                totalExported += results.Count;

                currentBatchTimer.Stop();
                Console.WriteLine("     • Processing time: {0:F2}s", currentBatchTimer.Elapsed.TotalSeconds);
                Console.WriteLine("     • Total exported so far: {0:N0}", totalExported);

                var lastDocument = results.Last().Document;
                if (lastDocument.TryGetValue(idFieldName, out object? idValue) && idValue != null)
                {
                    lastId = idValue.ToString();
                }
                else
                {
                    Console.WriteLine("     • ✗ Error: Could not retrieve ID field value from last document");
                    break;
                }

                if (results.Count < MaxBatchSize)
                {
                    Console.WriteLine("     • Status: Final batch (fewer documents than batch size)");
                    break;
                }

                batchNumber++;
            }

            batchTimer.Stop();
            Console.WriteLine("\n   Summary:");
            Console.WriteLine("     • Total batches: {0}", batchNumber);
            Console.WriteLine("     • Total documents exported: {0:N0}", totalExported);
            Console.WriteLine("     • Total export time: {0:F2}s", batchTimer.Elapsed.TotalSeconds);
            Console.WriteLine("     • Average throughput: {0:N0} docs/sec", (int)(totalExported / batchTimer.Elapsed.TotalSeconds));

            Console.WriteLine("\n[WriteIndexDocumentsWithCursor] ← Complete");
        }
        catch (Exception ex)
        {
            Console.WriteLine("\n   ✗ Cursor pagination failed at batch {0}: {1}", batchNumber, ex.Message);
            throw;
        }
    }

    static void ExportDocumentBatch(List<SearchResult<SearchDocument>> documents, string fileName)
    {
        var exportTimer = System.Diagnostics.Stopwatch.StartNew();
        
        try
        {
            Console.Write("     • Serializing and writing documents... ");
            
            string json = string.Empty;

            foreach (var doc in documents)
            {
                json += JsonSerializer.Serialize(doc.Document) + ",";
                // Handle geospatial data conversion
                json = json.Replace("\"Latitude\":", "\"type\": \"Point\", \"coordinates\": [");
                json = json.Replace("\"Longitude\":", "");
                json = json.Replace(",\"IsEmpty\":false,\"Z\":null,\"M\":null,\"CoordinateSystem\":{\"EpsgId\":4326,\"Id\":\"4326\",\"Name\":\"WGS84\"}", "]");
                json += "\n";
            }

            if (documents.Count > 0)
            {
                json = json.Substring(0, json.Length - 3); // remove trailing comma
                File.WriteAllText(fileName, "{\"value\": [");
                File.AppendAllText(fileName, json);
                File.AppendAllText(fileName, "}]}");
            }

            exportTimer.Stop();
            long fileSize = new FileInfo(fileName).Length;
            Console.WriteLine("✓ ({0:F2}s, {1:N0} bytes)", exportTimer.Elapsed.TotalSeconds, fileSize);
        }
        catch (Exception ex)
        {
            Console.WriteLine("✗ Export failed: {0}", ex.Message);
            throw;
        }
    }

    static string EscapeFilterValue(string value)
    {
        // Escape single quotes in filter values
        return value.Replace("'", "''");
    }

    static string? GetIDFieldName()
    {
        Console.Write("     [Getting ID field name] ");
        
        try
        {
            var schema = SourceIndexClient.GetIndex(SourceIndexName);
            foreach (var field in schema.Value.Fields)
            {
                if (field.IsKey ?? false)
                {
                    Console.WriteLine("✓ Found: '{0}'", field.Name);
                    return field.Name;
                }
            }
            Console.WriteLine("✗ No key field found");
        }
        catch (Exception ex)
        {
            Console.WriteLine("✗ Error: {0}", ex.Message);
        }

        return null;
    }

    static string GetIndexSchema()
    {
        Uri ServiceUri = new Uri("https://" + SourceSearchServiceName + ".search.windows.net");
        HttpClient HttpClient = new HttpClient();
        HttpClient.DefaultRequestHeaders.Add("api-key", SourceAdminKey);

        string Schema = string.Empty;
        try
        {
            Console.Write("        [Retrieving schema] ");
            var schemaTimer = System.Diagnostics.Stopwatch.StartNew();
            
            Uri uri = new Uri(ServiceUri, "/indexes/" + SourceIndexName);
            HttpResponseMessage response = AzureSearchHelper.SendSearchRequest(HttpClient, HttpMethod.Get, uri);
            AzureSearchHelper.EnsureSuccessfulSearchResponse(response);
            Schema = response.Content.ReadAsStringAsync().Result;
            
            schemaTimer.Stop();
            Console.WriteLine("✓ ({0:F2}s, {1:N0} bytes)", schemaTimer.Elapsed.TotalSeconds, Schema.Length);
        }
        catch (Exception ex)
        {
            Console.WriteLine("✗ Error retrieving schema: {0}", ex.Message);
            throw;
        }

        return Schema;
    }

    private static bool DeleteIndex()
    {
        Console.WriteLine("\n    Deleting target index: {0}", TargetIndexName);
        
        var deleteTimer = System.Diagnostics.Stopwatch.StartNew();
        
        try
        {
            TargetIndexClient.DeleteIndex(TargetIndexName);
            deleteTimer.Stop();
            Console.WriteLine("    ✓ Index deleted successfully ({0:F2}s)", deleteTimer.Elapsed.TotalSeconds);
            return true;
        }
        catch (Azure.RequestFailedException ex) when (ex.Status == 404)
        {
            deleteTimer.Stop();
            Console.WriteLine("    ℹ Index does not exist (no deletion needed) ({0:F2}s)", deleteTimer.Elapsed.TotalSeconds);
            return true;
        }
        catch (Exception ex)
        {
            deleteTimer.Stop();
            Console.WriteLine("    ✗ Error deleting index: {0}", ex.Message);
            return false;
        }
    }

    static void CreateTargetIndex()
    {
        Console.WriteLine("\n    Creating target index: {0}", TargetIndexName);
        
        var createTimer = System.Diagnostics.Stopwatch.StartNew();
        
        try
        {
            Console.Write("      [Loading schema file] ");
            string schemaPath = Path.Combine(BackupDirectory, SourceIndexName + ".schema");
            string json = File.ReadAllText(schemaPath);
            Console.WriteLine("✓");

            Console.Write("      [Updating index name] ");
            // Update the index name in the schema
            json = "{" + json.Substring(json.IndexOf("\"name\""));
            int indexOfIndexName = json.IndexOf("\"", json.IndexOf("name\"") + 5) + 1;
            int indexOfEndOfIndexName = json.IndexOf("\"", indexOfIndexName);
            json = json.Substring(0, indexOfIndexName) + TargetIndexName + json.Substring(indexOfEndOfIndexName);
            Console.WriteLine("✓");

            Console.Write("      [Sending to Azure Search] ");
            Uri ServiceUri = new Uri("https://" + TargetSearchServiceName + ".search.windows.net");
            HttpClient HttpClient = new HttpClient();
            HttpClient.DefaultRequestHeaders.Add("api-key", TargetAdminKey);

            Uri uri = new Uri(ServiceUri, "/indexes");
            HttpResponseMessage response = AzureSearchHelper.SendSearchRequest(HttpClient, HttpMethod.Post, uri, json);
            response.EnsureSuccessStatusCode();
            
            createTimer.Stop();
            Console.WriteLine("✓ ({0:F2}s)", createTimer.Elapsed.TotalSeconds);
        }
        catch (Exception ex)
        {
            createTimer.Stop();
            Console.WriteLine("✗ ({0:F2}s)", createTimer.Elapsed.TotalSeconds);
            Console.WriteLine("    ✗ Error creating target index: {0}", ex.Message);
        }
    }

    static int GetCurrentDocCount(SearchClient searchClient)
    {
        try
        {
            SearchOptions options = new SearchOptions
            {
                SearchMode = SearchMode.All,
                IncludeTotalCount = true
            };

            SearchResults<Dictionary<string, object>> response = searchClient.Search<Dictionary<string, object>>("*", options);
            int count = Convert.ToInt32(response.TotalCount);
            return count;
        }
        catch (Exception ex)
        {
            Console.WriteLine("  Error retrieving document count: {0}", ex.Message);
        }

        return -1;
    }

    static async Task ImportFromJSON()
    {
        Console.WriteLine("\n    Preparing to import documents from JSON files");
        
        var importTimer = System.Diagnostics.Stopwatch.StartNew();
        
        try
        {
            Uri ServiceUri = new Uri("https://" + TargetSearchServiceName + ".search.windows.net");
            HttpClient HttpClient = new HttpClient();
            HttpClient.DefaultRequestHeaders.Add("api-key", TargetAdminKey);
            HttpResponseMessage? response = null;
            
            string[] jsonFiles = Directory.GetFiles(BackupDirectory, SourceIndexName + "*.json").OrderBy(f => f).ToArray();
            
            if (jsonFiles.Length == 0)
            {
                Console.WriteLine("    ⚠ No JSON files found in backup directory");
                return;
            }
            
            Console.WriteLine("    Found {0} JSON file(s) to import:", jsonFiles.Length);
            Console.WriteLine("    • Total size: {0:N0} bytes\n", jsonFiles.Sum(f => new FileInfo(f).Length));
            
            int fileCount = 0;
            int totalDocumentsImported = 0;
            
            foreach (string fileName in jsonFiles)
            {
                fileCount++;
                var fileTimer = System.Diagnostics.Stopwatch.StartNew();
                var fileInfo = new FileInfo(fileName);
                
                Console.Write("      [{0}/{1}] {2} ({3:N0} bytes) ", fileCount, jsonFiles.Length, Path.GetFileName(fileName), fileInfo.Length);
                
                string json = File.ReadAllText(fileName);
                
                // Count documents in this batch (parse JSON and count "value" array items)
                try
                {
                    using (JsonDocument doc = JsonDocument.Parse(json))
                    {
                        if (doc.RootElement.TryGetProperty("value", out JsonElement valueArray) && valueArray.ValueKind == JsonValueKind.Array)
                        {
                            totalDocumentsImported += valueArray.GetArrayLength();
                        }
                    }
                }
                catch { }
                
                Uri uri = new Uri(ServiceUri, "/indexes/" + TargetIndexName + "/docs/index");
                response = AzureSearchHelper.SendSearchRequest(HttpClient, HttpMethod.Post, uri, json);
                response.EnsureSuccessStatusCode();
                
                fileTimer.Stop();
                Console.WriteLine("✓ ({0:F2}s)", fileTimer.Elapsed.TotalSeconds);
            }
            
            importTimer.Stop();
            Console.WriteLine("\n    ✓ All {0} file(s) imported successfully", jsonFiles.Length);
            Console.WriteLine("      Documents: {0:N0} | Time: {1:F2}s | Speed: {2:N0} docs/sec", 
                totalDocumentsImported, 
                importTimer.Elapsed.TotalSeconds,
                (int)(totalDocumentsImported / importTimer.Elapsed.TotalSeconds));
        }
        catch (Exception ex)
        {
            importTimer.Stop();
            Console.WriteLine("\n    ✗ Import failed: {0}", ex.Message);
            throw;
        }
    }

    static void CleanupBackupFiles()
    {
        Console.WriteLine("\n    Removing backup JSON files from backup directory");
        
        try
        {
            // Find all JSON backup files and schema files for this index
            string[] jsonFiles = Directory.GetFiles(BackupDirectory, SourceIndexName + "*.json");
            string schemaFile = Path.Combine(BackupDirectory, SourceIndexName + ".schema");
            
            // Combine both file types
            List<string> filesToDelete = new List<string>(jsonFiles);
            if (File.Exists(schemaFile))
            {
                filesToDelete.Add(schemaFile);
            }

            if (filesToDelete.Count == 0)
            {
                Console.WriteLine("    ℹ No backup files to clean up");
                return;
            }

            var cleanupTimer = System.Diagnostics.Stopwatch.StartNew();
            long totalBytesDeleted = 0;

            foreach (string fileName in filesToDelete)
            {
                try
                {
                    long fileSize = new FileInfo(fileName).Length;
                    File.Delete(fileName);
                    totalBytesDeleted += fileSize;
                    Console.WriteLine("      ✓ Deleted: {0}", Path.GetFileName(fileName));
                }
                catch (Exception ex)
                {
                    Console.WriteLine("      ⚠ Could not delete {0}: {1}", Path.GetFileName(fileName), ex.Message);
                }
            }

            cleanupTimer.Stop();
            Console.WriteLine("    ✓ Cleanup complete: {0} file(s) removed ({1:N0} bytes freed) ({2:F2}s)", 
                filesToDelete.Count, totalBytesDeleted, cleanupTimer.Elapsed.TotalSeconds);
        }
        catch (Exception ex)
        {
            Console.WriteLine("    ✗ Cleanup failed: {0}", ex.Message);
        }
    }

    static void CleanupOldBackupFiles()
    {
        Console.WriteLine("\n    Removing old backup files from previous backups");
        
        try
        {
            // Find all JSON backup files and schema files for this index
            string[] jsonFiles = Directory.GetFiles(BackupDirectory, SourceIndexName + "_*.json");
            string schemaFile = Path.Combine(BackupDirectory, SourceIndexName + ".schema");
            
            // Combine both file types
            List<string> filesToDelete = new List<string>(jsonFiles);
            if (File.Exists(schemaFile))
            {
                filesToDelete.Add(schemaFile);
            }

            if (filesToDelete.Count == 0)
            {
                Console.WriteLine("    ℹ No old backup files to clean up");
                return;
            }

            var cleanupTimer = System.Diagnostics.Stopwatch.StartNew();
            long totalBytesDeleted = 0;

            foreach (string fileName in filesToDelete)
            {
                try
                {
                    long fileSize = new FileInfo(fileName).Length;
                    File.Delete(fileName);
                    totalBytesDeleted += fileSize;
                    Console.WriteLine("      ✓ Deleted: {0}", Path.GetFileName(fileName));
                }
                catch (Exception ex)
                {
                    Console.WriteLine("      ⚠ Could not delete {0}: {1}", Path.GetFileName(fileName), ex.Message);
                }
            }

            cleanupTimer.Stop();
            Console.WriteLine("    ✓ Cleanup complete: {0} file(s) removed ({1:N0} bytes freed) ({2:F2}s)", 
                filesToDelete.Count, totalBytesDeleted, cleanupTimer.Elapsed.TotalSeconds);
        }
        catch (Exception ex)
        {
            Console.WriteLine("    ✗ Cleanup failed: {0}", ex.Message);
        }
    }

    static bool PromptForContinuation(string message)
    {
        Console.WriteLine("\n╔════════════════════════════════════════════════════════════╗");
        Console.WriteLine("║ ⚠ USER CONFIRMATION REQUIRED                              ║");
        Console.WriteLine("╚════════════════════════════════════════════════════════════╝");
        Console.WriteLine("\n  {0}", message);
        Console.WriteLine("\n  Press 'Y' to continue or any other key to cancel...");
        
        string? input = Console.ReadLine();
        
        if (input != null && input.Equals("Y", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        
        return false;
    }
}
