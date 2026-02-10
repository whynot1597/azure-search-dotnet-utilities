using System;
using System.Collections.Generic;

namespace AzureSearchBackupRestoreIndex.Models
{
    /// <summary>
    /// Represents a comparison mismatch between blob metadata and index document.
    /// </summary>
    public class FieldMismatch
    {
        public string FieldName { get; set; } = string.Empty;
        public object? BlobValue { get; set; }
        public object? IndexValue { get; set; }
    }

    /// <summary>
    /// Represents the result of comparing a blob's metadata with a search index document.
    /// </summary>
    public class ComparisonResult
    {
        public string BlobName { get; set; } = string.Empty;
        public string? IndexDocumentId { get; set; }
        public ComparisonStatus Status { get; set; }
        public List<FieldMismatch> Mismatches { get; set; }
        public string? ErrorMessage { get; set; }

        public ComparisonResult()
        {
            Mismatches = new List<FieldMismatch>();
        }
    }

    /// <summary>
    /// Overall summary of metadata comparison results.
    /// </summary>
    public class ComparisonSummary
    {
        public int TotalBlobs { get; set; }
        public int TotalDocuments { get; set; }
        public int FullMatches { get; set; }
        public int PartialMatches { get; set; }
        public int MissingInIndex { get; set; }
        public int Errors { get; set; }
        public List<ComparisonResult> Results { get; set; }
        public TimeSpan Duration { get; set; }

        public ComparisonSummary()
        {
            Results = new List<ComparisonResult>();
        }
    }

    /// <summary>
    /// Status of a comparison between blob and index document.
    /// </summary>
    public enum ComparisonStatus
    {
        /// <summary>
        /// All compared fields match perfectly.
        /// </summary>
        FullMatch,

        /// <summary>
        /// Some fields match, but there are differences.
        /// </summary>
        PartialMatch,

        /// <summary>
        /// Blob metadata could not be found in the index.
        /// </summary>
        MissingInIndex,

        /// <summary>
        /// An error occurred during comparison.
        /// </summary>
        Error
    }
}
