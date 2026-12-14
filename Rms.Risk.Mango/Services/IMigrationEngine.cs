/* 
 *                                dbMango
 *
 * Copyright 2025 Deutsche Bank AG
 * SPDX-License-Identifier: Apache-2.0
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *     http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */
﻿using System.Security.Claims;
using MongoDB.Bson;

namespace Rms.Risk.Mango.Services;

/// <summary>Describes a migration operation and tracks its progress.</summary>
public class MigrationJob
{
    /// <summary>Identifies the migration operation.</summary>
    public enum JobType
    {
        /// <summary>Copies data between databases.</summary>
        Copy,
        /// <summary>Exports data for download.</summary>
        Download,
        /// <summary>Imports uploaded data.</summary>
        Upload
    }

    /// <summary>Tracks the migration of an individual collection.</summary>
    public class CollectionJob
    {
        /// <summary>Gets or sets the UTC start time.</summary>
        public DateTime      StartedAtUtc          { get; set; }
        /// <summary>Gets or sets the UTC finish time.</summary>
        public DateTime      FinishedAtUtc         { get; set; }
        /// <summary>Gets the source collection name.</summary>
        public string        SourceCollection      { get; init; } = "";
        /// <summary>Gets the destination collection name.</summary>
        public string        DestinationCollection { get; init; } = "";
        /// <summary>Gets or sets the optional source filter.</summary>
        public BsonDocument? Filter                { get; set; }
        /// <summary>Gets or sets the optional source projection.</summary>
        public BsonDocument? Projection            { get; set; }

        /// <summary>Gets or sets the number of source documents to process.</summary>
        public long       Count     { get; set; }
        /// <summary>Gets or sets the number of documents cleared from the destination, if known.</summary>
        public long?      Cleared   { get; set; }
        /// <summary>Gets or sets the number of documents processed.</summary>
        public long       Copied    { get; set; }
        /// <summary>Gets the processed fraction, or zero when the count is zero.</summary>
        public double     Progress  => Count == 0 ? 0.0 : Copied / (double)Count;
        /// <summary>Gets or sets whether collection processing has finished.</summary>
        public bool       Complete  { get; set; }
        /// <summary>Gets or sets an exception encountered while processing.</summary>
        public Exception? Exception { get; set; }

        /// <summary>Gets the exception message, or an empty string if no exception occurred.</summary>
        public string Error => Exception?.Message ?? "";

        /// <inheritdoc />
        public override string ToString()
            => $"{SourceCollection} -> {DestinationCollection} ({Count} {Cleared} {Progress:P2}) {Error}";

        /// <summary>Gets the average number of processed documents per elapsed second.</summary>
        public double DocsPerSecond
        {
            get
            {
                if (Copied == 0 || Elapsed == TimeSpan.Zero)
                    return 0.0;

                return Copied / Elapsed.TotalSeconds;
            }
        }

        /// <summary>Gets elapsed time, using the finish time once complete.</summary>
        public TimeSpan Elapsed
        {
            get
            {
                if ( StartedAtUtc == default)
                    return TimeSpan.Zero;

                var end      = Complete ? FinishedAtUtc : DateTime.UtcNow;
                var duration = end - StartedAtUtc;

                return duration;
            }
        }

        /// <summary>Estimates remaining time from the current average throughput.</summary>
        public TimeSpan Remaining
        {
            get
            {
                var dps = DocsPerSecond;
                if (dps == 0)
                    return TimeSpan.Zero;

                return TimeSpan.FromSeconds((Count - Copied) / dps);
            }
        }


        /// <summary>Gets or sets total read time in milliseconds.</summary>
        public long TotalReadMSec  { get; set;}
        /// <summary>Gets or sets total write time in milliseconds.</summary>
        public long TotalWriteMSec { get; set;}

        /// <summary>Gets the average read throughput in documents per second.</summary>
        public double ReadDPS
        {
            get
            {
                if (Copied == 0 || TotalReadMSec == 0L )
                    return 0.0;

                return 1000.0 * Copied / TotalReadMSec;
            }
        }

        /// <summary>Gets the average write throughput in documents per second.</summary>
        public double WriteDPS
        {
            get
            {
                if (Copied == 0 || TotalWriteMSec == 0L)
                    return 0.0;

                return 1000.0 * Copied / TotalWriteMSec;
            }
        }

    }

    /// <summary>Gets the job identifier.</summary>
    public int      JobId                       { get; init; } = ++_jobId;
    /// <summary>Gets the type of operation.</summary>
    public JobType  Type                        { get; init; } = JobType.Copy;
    /// <summary>Gets or sets the associated change ticket.</summary>
    public string   Ticket                      { get; set; }  = "";
    /// <summary>Gets the requesting user's email address.</summary>
    public string   Email                       { get; init; } = "";
    /// <summary>Gets or sets the UTC start time.</summary>
    public DateTime StartedAtUtc                { get; set; }
    /// <summary>Gets or sets the UTC finish time.</summary>
    public DateTime FinishedAtUtc               { get; set; }
    /// <summary>Gets the source database name.</summary>
    public string   SourceDatabase              { get; init; } = "";
    /// <summary>Gets the source database instance.</summary>
    public string   SourceDatabaseInstance      { get; init; } = "";
    /// <summary>Gets the destination database name.</summary>
    public string   DestinationDatabase         { get; init; } = "";
    /// <summary>Gets the destination database instance.</summary>
    public string   DestinationDatabaseInstance { get; init; } = "";
    /// <summary>Gets the document batch size.</summary>
    public int      BatchSize                   { get; init; } = 1_000;
    /// <summary>Gets whether writes use upsert behavior.</summary>
    public bool     Upsert                      { get; init; }
    /// <summary>Gets whether destination data is cleared before writing.</summary>
    public bool     ClearDestinationBefore      { get; init; }
    /// <summary>Gets whether indexes are disabled during migration.</summary>
    public bool     DisableIndexes              { get; init; } = false;
    /// <summary>Gets whether downloaded data is pretty-printed.</summary>
    public bool     PrettyPrint                 { get; init; } = false; // for Download

    /// <summary>Gets the per-collection progress records.</summary>
    public List<CollectionJob> Status                      { get; init; } = [];
    /// <summary>Gets or sets whether the job has finished.</summary>
    public bool                Complete                    { get; set; }
    /// <summary>Gets or sets an exception encountered by the job.</summary>
    public Exception?          Exception                   { get; set; }

    private static int _jobId;

    /// <summary>Gets the exception message, or an empty string if no exception occurred.</summary>
    public string Error => Exception?.Message ?? "";

    /// <summary>
    /// For Type.Upload, this is the temp file name with the zip just uploaded by user.
    /// </summary>
    public string UploadedFileName { get; init; } = "";

    /// <summary>
    /// For Type.Download, this is the result of the download operation, e.g. URL you need to access to download the file.
    /// </summary>
    public string DownloadUrl { get; set; } = "";

    /// <summary>
    /// Maximum number of parallel write operations to run for this job.
    /// </summary>
    public int MaxDegreeOfParallelism { get; set; } = 5;

    /// <inheritdoc />
    public override string ToString()
        => Type switch
        {
            JobType.Copy     => $"[{JobId:000}] Migrate {SourceDatabase} -> {DestinationDatabase} ({Status.Count}): {Email}",
            JobType.Download => $"[{JobId:000}] Download from {SourceDatabase} ({Status.Count}): {Email}",
            JobType.Upload   => $"[{JobId:000}] Upload to {SourceDatabase} ({Status.Count}): {Email}",
            _                => $"[{JobId:000}] {Type} {SourceDatabase} -> {DestinationDatabase} ({Status.Count}): {Email}"
        };
}

/// <summary>Queues, lists and cancels database migration jobs.</summary>
public interface IMigrationEngine
{
    /// <summary>Lists migration jobs.</summary>
    List<MigrationJob> List();
    /// <summary>Queues a job on behalf of the specified user.</summary>
    Task               Add(MigrationJob    job, ClaimsPrincipal user);
    /// <summary>Requests cancellation of a job on behalf of the specified user.</summary>
    Task               Cancel(MigrationJob job, ClaimsPrincipal user);
}