using System;
using System.Collections.Generic;
using System.Linq;
using AzureSearchBackupRestoreIndex.Models;

namespace AzureSearchBackupRestoreIndex.Services
{
    /// <summary>
    /// Service for generating and displaying comparison reports.
    /// </summary>
    public class ComparisonReportService
    {
        public void PrintComparisonSummary(ComparisonSummary summary)
        {
            Console.WriteLine("\n╔════════════════════════════════════════════════════════════╗");
            Console.WriteLine("║ METADATA COMPARISON RESULTS                                ║");
            Console.WriteLine("╚════════════════════════════════════════════════════════════╝");

            Console.WriteLine("\n  OVERVIEW:");
            Console.WriteLine("  • Total blobs:        {0:N0}", summary.TotalBlobs);
            Console.WriteLine("  • Total documents:    {0:N0}", summary.TotalDocuments);
            Console.WriteLine("  • Comparison time:    {0:hh\\:mm\\:ss}", summary.Duration);

            Console.WriteLine("\n  RESULTS:");
            Console.WriteLine("  • Full matches:       {0:N0} ({1:P1})", summary.FullMatches, GetPercentage(summary.FullMatches, summary.TotalBlobs));
            Console.WriteLine("  • Partial matches:    {0:N0} ({1:P1})", summary.PartialMatches, GetPercentage(summary.PartialMatches, summary.TotalBlobs));
            Console.WriteLine("  • Missing in index:   {0:N0} ({1:P1})", summary.MissingInIndex, GetPercentage(summary.MissingInIndex, summary.TotalBlobs));
            Console.WriteLine("  • Errors:             {0:N0}", summary.Errors);

            var mismatchCount = summary.Results.Where(r => r.Status == ComparisonStatus.PartialMatch).ToList();

            if (mismatchCount.Count > 0)
            {
                Console.WriteLine("\n  FIELD MISMATCHES FOUND: {0:N0} blob(s) with field differences", mismatchCount.Count);

                if (mismatchCount.Count <= 10)
                {
                    Console.WriteLine("\n  Details:");
                    foreach (var result in mismatchCount)
                    {
                        PrintMismatchDetails(result);
                    }
                }
                else
                {
                    Console.WriteLine("\n  First 10 mismatches:");
                    foreach (var result in mismatchCount.Take(10))
                    {
                        PrintMismatchDetails(result);
                    }
                    Console.WriteLine("\n  ... and {0:N0} more", mismatchCount.Count - 10);
                }
            }

            var missingInIndex = summary.Results.Where(r => r.Status == ComparisonStatus.MissingInIndex).ToList();
            if (missingInIndex.Count > 0)
            {
                Console.WriteLine("\n  BLOBS MISSING FROM INDEX: {0:N0}", missingInIndex.Count);

                if (missingInIndex.Count <= 10)
                {
                    foreach (var result in missingInIndex)
                    {
                        Console.WriteLine("    • {0}", result.BlobName);
                    }
                }
                else
                {
                    foreach (var result in missingInIndex.Take(10))
                    {
                        Console.WriteLine("    • {0}", result.BlobName);
                    }
                    Console.WriteLine("    ... and {0:N0} more", missingInIndex.Count - 10);
                }
            }

            var errors = summary.Results.Where(r => r.Status == ComparisonStatus.Error).ToList();
            if (errors.Count > 0)
            {
                Console.WriteLine("\n  COMPARISON ERRORS: {0:N0}", errors.Count);

                if (errors.Count <= 5)
                {
                    foreach (var result in errors)
                    {
                        Console.WriteLine("    • {0}: {1}", result.BlobName, result.ErrorMessage);
                    }
                }
                else
                {
                    foreach (var result in errors.Take(5))
                    {
                        Console.WriteLine("    • {0}: {1}", result.BlobName, result.ErrorMessage);
                    }
                    Console.WriteLine("    ... and {0:N0} more", errors.Count - 5);
                }
            }

            Console.WriteLine();
        }

        public void PrintDetailedReport(ComparisonSummary summary, string? outputPath = null)
        {
            var lines = new List<string>();
            
            lines.Add("METADATA COMPARISON DETAILED REPORT");
            lines.Add("====================================\n");
            lines.Add($"Generated: {DateTime.UtcNow:O}");
            lines.Add($"Total Blobs: {summary.TotalBlobs}");
            lines.Add($"Total Documents: {summary.TotalDocuments}");
            lines.Add($"Duration: {summary.Duration:hh\\:mm\\:ss}\n");

            lines.Add("SUMMARY:");
            lines.Add($"  Full matches:     {summary.FullMatches:N0} ({GetPercentage(summary.FullMatches, summary.TotalBlobs):P1})");
            lines.Add($"  Partial matches:  {summary.PartialMatches:N0} ({GetPercentage(summary.PartialMatches, summary.TotalBlobs):P1})");
            lines.Add($"  Missing in index: {summary.MissingInIndex:N0} ({GetPercentage(summary.MissingInIndex, summary.TotalBlobs):P1})");
            lines.Add($"  Errors:           {summary.Errors:N0}\n");

            lines.Add("DETAILED RESULTS:");
            lines.Add("================\n");

            foreach (var result in summary.Results.OrderByDescending(r => r.Status))
            {
                lines.Add($"Blob: {result.BlobName}");
                lines.Add($"  Status: {result.Status}");

                if (!string.IsNullOrEmpty(result.ErrorMessage))
                {
                    lines.Add($"  Error: {result.ErrorMessage}");
                }

                if (result.Mismatches.Count > 0)
                {
                    // Separate mismatches into categories
                    var metadataMissing = result.Mismatches.Where(m => m.IndexValue == null).ToList();
                    var indexMissing = result.Mismatches.Where(m => m.BlobValue == null).ToList();
                    var valueMismatches = result.Mismatches.Where(m => m.BlobValue != null && m.IndexValue != null).ToList();

                    if (metadataMissing.Any())
                    {
                        lines.Add("  Metadata fields NOT in index:");
                        foreach (var mismatch in metadataMissing)
                        {
                            lines.Add($"    - {mismatch.FieldName}: {FormatValue(mismatch.BlobValue)}");
                        }
                    }

                    if (indexMissing.Any())
                    {
                        lines.Add("  Index fields NOT in metadata:");
                        foreach (var mismatch in indexMissing)
                        {
                            lines.Add($"    - {mismatch.FieldName}: {FormatValue(mismatch.IndexValue)}");
                        }
                    }

                    if (valueMismatches.Any())
                    {
                        lines.Add("  Field value mismatches:");
                        foreach (var mismatch in valueMismatches)
                        {
                            lines.Add($"    - {mismatch.FieldName}:");
                            lines.Add($"        Metadata: {FormatValue(mismatch.BlobValue)}");
                            lines.Add($"        Index:    {FormatValue(mismatch.IndexValue)}");
                        }
                    }
                }
                lines.Add("");
            }

            if (!string.IsNullOrEmpty(outputPath))
            {
                System.IO.File.WriteAllLines(outputPath, lines);
                Console.WriteLine($"\n  ✓ Detailed report saved to: {outputPath}");
            }
        }

        private void PrintMismatchDetails(ComparisonResult result)
        {
            Console.WriteLine("\n    Blob: {0}", result.BlobName);
            
            // Separate mismatches into categories
            var metadataMissing = result.Mismatches.Where(m => m.IndexValue == null).ToList();
            var indexMissing = result.Mismatches.Where(m => m.BlobValue == null).ToList();
            var valueMismatches = result.Mismatches.Where(m => m.BlobValue != null && m.IndexValue != null).ToList();

            // Show metadata fields missing from index
            if (metadataMissing.Any())
            {
                Console.WriteLine("      ⚠ Metadata fields NOT in index:");
                foreach (var mismatch in metadataMissing)
                {
                    Console.WriteLine("        • {0}: {1}", mismatch.FieldName, FormatValue(mismatch.BlobValue));
                }
            }

            // Show index fields missing from metadata
            if (indexMissing.Any())
            {
                Console.WriteLine("      ⚠ Index fields NOT in metadata:");
                foreach (var mismatch in indexMissing)
                {
                    Console.WriteLine("        • {0}: {1}", mismatch.FieldName, FormatValue(mismatch.IndexValue));
                }
            }

            // Show value mismatches
            if (valueMismatches.Any())
            {
                Console.WriteLine("      ⚠ Field value mismatches:");
                foreach (var mismatch in valueMismatches)
                {
                    Console.WriteLine("        • {0}:", mismatch.FieldName);
                    Console.WriteLine("          Metadata: {0}", FormatValue(mismatch.BlobValue));
                    Console.WriteLine("          Index:    {0}", FormatValue(mismatch.IndexValue));
                }
            }
        }

        private string FormatValue(object? value)
        {
            if (value == null)
                return "(null)";

            return value.ToString() ?? "(null)";
        }

        private double GetPercentage(int part, int total)
        {
            if (total == 0)
                return 0;

            return (double)part / total;
        }
    }
}
