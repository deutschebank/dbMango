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
using MongoDB.Driver;

namespace Rms.Risk.Mango.Pivot.Core.MongoDb;

/// <summary>Authentication settings for a MongoDB connection.</summary>
public class MongoDbAuth
{
    /// <summary>Gets or sets the user name.</summary>
    public string  User         { get; set; } = MongoDbConfig.MongoDbUser    ;
    /// <summary>Gets or sets the password.</summary>
    public string  Password     { get; set; } = MongoDbConfig.MongoDbPassword;
    /// <summary>Gets or sets the authentication database.</summary>
    public string? AuthDatabase { get; set; } = MongoDbConfig.MongoDbAuthDatabase;
    /// <summary>Gets or sets the authentication method.</summary>
    public string? Method       { get; set; } = MongoDbConfig.MongoDbAuthMethod;

    /// <summary>Copies the authentication settings.</summary>
    public MongoDbAuth Clone()
        => new()
        {
            User         = User        ,
            Password     = Password    ,
            AuthDatabase = AuthDatabase,
            Method       = Method
        };
}

/// <summary>MongoDB connection pool, timeout, retry and cache settings.</summary>
public class MongoDbSettings
{
    /// <summary>Gets or sets the socket timeout.</summary>
    public TimeSpan MongoDbSocketTimeout          { get; set; } = MongoDbConfig.MongoDbSocketTimeout         ;
    /// <summary>Gets or sets the server selection timeout.</summary>
    public TimeSpan MongoDbServerSelectionTimeout { get; set; } = MongoDbConfig.MongoDbServerSelectionTimeout;
    /// <summary>Gets or sets the connection timeout.</summary>
    public TimeSpan MongoDbConnectTimeout         { get; set; } = MongoDbConfig.MongoDbConnectTimeout        ;
    /// <summary>Gets or sets the minimum connection pool size.</summary>
    public int      MongoDbMinConnectionPoolSize  { get; set; } = MongoDbConfig.MongoDbMinConnectionPoolSize ;
    /// <summary>Gets or sets the maximum connection pool size.</summary>
    public int      MongoDbMaxConnectionPoolSize  { get; set; } = MongoDbConfig.MongoDbMaxConnectionPoolSize ;
    /// <summary>Gets or sets the maximum connection idle time.</summary>
    public TimeSpan MaxConnectionIdleTime         { get; set; } = MongoDbConfig.MongoDbMaxConnectionIdleTime        ;
    /// <summary>Gets or sets the maximum connection lifetime.</summary>
    public TimeSpan MaxConnectionLifeTime         { get; set; } = MongoDbConfig.MongoDbMaxConnectionLifeTime        ;
    /// <summary>Gets or sets the query timeout.</summary>
    public TimeSpan MongoDbQueryTimeout           { get; set; } = MongoDbConfig.MongoDbQueryTimeout          ;
    /// <summary>Gets or sets the ping timeout in seconds.</summary>
    public int      MongoDbPingTimeoutSec         { get; set; } = MongoDbConfig.MongoDbPingTimeoutSec        ;
    /// <summary>Gets or sets the query batch size.</summary>
    public int      MongoDbQueryBatchSize         { get; set; } = MongoDbConfig.MongoDbQueryBatchSize        ;
    /// <summary>Gets or sets the number of connection attempts.</summary>
    public int      MongoDbConnectionRetries      { get; set; } = MongoDbConfig.MongoDbConnectionRetries     ;
    /// <summary>Gets or sets the retry delay in seconds.</summary>
    public int      MongoDbRetryTimeoutSec        { get; set; } = MongoDbConfig.MongoDbRetryTimeoutSec       ;
    /// <summary>Gets or sets the collection metadata cache duration.</summary>
    public TimeSpan CollectionsCachingPeriod      { get; set; } = TimeSpan.FromHours(2);
}

/// <summary>Connection and authentication configuration for a MongoDB instance.</summary>
public class MongoDbConfigRecord
{
    /// <summary>Gets or sets the MongoDB connection URL.</summary>
    public string       MongoDbUrl                { get; set; } = MongoDbConfig.MongoDbUrl                   ;
    /// <summary>Gets or sets the default database name.</summary>
    public string       MongoDbDatabase           { get; set; } = MongoDbConfig.MongoDbDatabase              ;
    /// <summary>Gets or sets the standard authentication settings.</summary>
    public MongoDbAuth? Auth                      { get; set; }
    /// <summary>Gets or sets the optional administrator authentication settings.</summary>
    public MongoDbAuth? AdminAuth                 { get; set; }
    /// <summary>Gets or sets whether to connect directly to a server.</summary>
    public bool         DirectConnection          { get; set; } = MongoDbConfig.MongoDbDirectConnection             ;
    /// <summary>Gets or sets whether TLS is used.</summary>
    public bool         UseTls                    { get; set; } = MongoDbConfig.MongoDbUseTls                       ;
    /// <summary>Gets or sets whether client certificates are sent.</summary>
    public bool         SendClientCertificates    { get; set; } = MongoDbConfig.MongoDbSendClientCertificates;
    /// <summary>Gets or sets whether direct shard access is allowed.</summary>
    public bool         AllowShardAccess          { get; set; } = MongoDbConfig.MongoDbAllowShardAccess;
    /// <summary>Gets or sets whether dbMango-specific collections are disabled.</summary>
    public bool         DisableDbMangoCollections { get; set; }

    /// <inheritdoc />
    public override string ToString() => GetKey();

    /// <summary>Gets a connection identifier without passwords, optionally overriding the database name.</summary>
    public string GetKey(string? databaseInstance = null)
        => $"Url=\"{MongoDbUrl}\" Database=\"{databaseInstance ?? MongoDbDatabase}\" Direct={DirectConnection} Tls={UseTls} User=\"{Auth?.User ?? "null"}\" AdminUser=\"{AdminAuth?.User ?? Auth?.User ?? "null"}\"";

    /// <summary>Copies the connection configuration and its authentication records.</summary>
    public MongoDbConfigRecord Clone()
        => new()
        {
            MongoDbUrl                = MongoDbUrl         ,
            MongoDbDatabase           = MongoDbDatabase    ,
            Auth                      = Auth?.Clone()      ,
            AdminAuth                 = AdminAuth?.Clone() ,
            DirectConnection          = DirectConnection   ,
            UseTls                    = UseTls             ,
            AllowShardAccess          = AllowShardAccess   ,
            DisableDbMangoCollections = DisableDbMangoCollections
        };

    /// <summary>Rejects an unset placeholder MongoDB URL.</summary>
    public void Check()
    {
        if (MongoDbUrl.StartsWith("<<"))
            throw new ApplicationException($"Invalid MongoDB URL: {MongoDbUrl}");
    }
}

/// <summary>
/// Do not use these values directly. Always use see  <see cref="MongoDbConfig.GetConfigRecord"/>.
/// </summary>
public static class MongoDbConfig
{
    // MongoDbConfigRecord
    /// <summary>Default MongoDB connection URL.</summary>
    public static string MongoDbUrl           = "<<NOT SET>>";
    /// <summary>Default database name.</summary>
    public static string MongoDbDatabase      = "System";
    /// <summary>Default standard user name.</summary>
    public static string MongoDbUser          = "";
    /// <summary>Default standard user password.</summary>
    public static string MongoDbPassword      = "";
    /// <summary>Default authentication method.</summary>
    public static string MongoDbAuthMethod    = "";
    /// <summary>Default authentication database.</summary>
    public static string MongoDbAuthDatabase  = "admin";
    /// <summary>Default administrator user name.</summary>
    public static string MongoDbAdminUser     = "";
    /// <summary>Default administrator password.</summary>
    public static string MongoDbAdminPassword = "";
    /// <summary>Default administrator authentication database.</summary>
    public static string MongoDbAdminDatabase = "admin";
    /// <summary>Default direct connection setting.</summary>
    public static bool   MongoDbDirectConnection;
    /// <summary>Default shard access setting.</summary>
    public static bool   MongoDbAllowShardAccess;
    /// <summary>Default TLS setting.</summary>
    public static bool   MongoDbUseTls;
    /// <summary>Default client certificate setting.</summary>
    public static bool   MongoDbSendClientCertificates;

    // MongoDbSettings
    /// <summary>Default socket timeout.</summary>
    public static TimeSpan MongoDbSocketTimeout          = MongoDefaults.SocketTimeout;
    /// <summary>Default server selection timeout.</summary>
    public static TimeSpan MongoDbServerSelectionTimeout = MongoDefaults.ServerSelectionTimeout;
    /// <summary>Default connection timeout.</summary>
    public static TimeSpan MongoDbConnectTimeout         = MongoDefaults.ConnectTimeout;
    /// <summary>Default minimum connection pool size.</summary>
    public static int      MongoDbMinConnectionPoolSize  = MongoDefaults.MinConnectionPoolSize;
    /// <summary>Default maximum connection pool size.</summary>
    public static int      MongoDbMaxConnectionPoolSize  = MongoDefaults.MaxConnectionPoolSize;
    /// <summary>Default maximum connection idle time.</summary>
    public static TimeSpan MongoDbMaxConnectionIdleTime  = MongoDefaults.MaxConnectionIdleTime; // TimeSpan.FromHours(8); // mongo default - 10 mins
    /// <summary>Default maximum connection lifetime.</summary>
    public static TimeSpan MongoDbMaxConnectionLifeTime  = MongoDefaults.MaxConnectionLifeTime; // TimeSpan.FromHours(8); // mongo default - 30 mins
    /// <summary>Default query timeout.</summary>
    public static TimeSpan MongoDbQueryTimeout           = TimeSpan.FromMinutes(60);
    /// <summary>Default ping timeout in seconds.</summary>
    public static int      MongoDbPingTimeoutSec         = 60;
    /// <summary>Default query batch size.</summary>
    public static int      MongoDbQueryBatchSize         = 5_000;
    /// <summary>Default number of connection attempts.</summary>
    public static int      MongoDbConnectionRetries      = 5;
    /// <summary>Default retry delay in seconds.</summary>
    public static int      MongoDbRetryTimeoutSec        = 5;

    /// <summary>Creates and validates a connection record from the current defaults.</summary>
    public static MongoDbConfigRecord GetConfigRecord()
    {
        var res = new MongoDbConfigRecord
        {
            MongoDbUrl             = MongoDbUrl,
            MongoDbDatabase        = MongoDbDatabase,
            DirectConnection       = MongoDbDirectConnection, 
            UseTls                 = MongoDbUseTls,
            SendClientCertificates = MongoDbSendClientCertificates,
            AllowShardAccess       = MongoDbAllowShardAccess
        };

        if ( !string.IsNullOrEmpty(MongoDbUser) || !string.IsNullOrEmpty(MongoDbPassword) )
        {
            res.Auth = new ()
            {
                User         = MongoDbUser,
                Password     = MongoDbPassword,
                AuthDatabase = MongoDbAuthDatabase,
                Method       = MongoDbAuthMethod
            };
        }

        if ( !string.IsNullOrEmpty(MongoDbAdminUser) || !string.IsNullOrEmpty(MongoDbAdminPassword) )
        {
            res.AdminAuth = new ()
            {
                User         = MongoDbAdminUser,
                Password     = MongoDbAdminPassword,
                AuthDatabase = MongoDbAdminDatabase,
                Method       = MongoDbAuthMethod
            };
        }

        res.Check();
        return res;
    }

    /// <summary>Creates connection settings from the current defaults.</summary>
    public static MongoDbSettings GetSettings()
    {
        var res =  new MongoDbSettings
        {
            MongoDbSocketTimeout          = MongoDbSocketTimeout,
            MongoDbServerSelectionTimeout = MongoDbServerSelectionTimeout,
            MongoDbConnectTimeout         = MongoDbConnectTimeout,
            MongoDbMinConnectionPoolSize  = MongoDbMinConnectionPoolSize,
            MongoDbMaxConnectionPoolSize  = MongoDbMaxConnectionPoolSize,
            MaxConnectionIdleTime         = MongoDbMaxConnectionIdleTime,
            MaxConnectionLifeTime         = MongoDbMaxConnectionLifeTime,
            MongoDbQueryTimeout           = MongoDbQueryTimeout,
            MongoDbPingTimeoutSec         = MongoDbPingTimeoutSec,
            MongoDbQueryBatchSize         = MongoDbQueryBatchSize,
            MongoDbConnectionRetries      = MongoDbConnectionRetries,
            MongoDbRetryTimeoutSec        = MongoDbRetryTimeoutSec,
        };
        return res;
    }

    /// <summary>Updates the defaults from a validated connection record and settings.</summary>
    public static void CopyFrom(MongoDbConfigRecord rec, MongoDbSettings settings)
    {
        rec.Check();

        MongoDbUrl                    = rec.MongoDbUrl;
        MongoDbDatabase               = rec.MongoDbDatabase;
        MongoDbUser                   = rec.Auth?.User ?? "";
        MongoDbPassword               = rec.Auth?.Password ?? "";
        MongoDbAuthDatabase           = rec.Auth?.AuthDatabase ?? "admin";
        MongoDbAuthMethod             = rec.Auth?.Method ?? "";
        MongoDbAdminUser              = rec.AdminAuth?.User ?? "";
        MongoDbAdminPassword          = rec.AdminAuth?.Password ?? "";
        MongoDbAdminDatabase          = rec.AdminAuth?.AuthDatabase ?? "admin";
        MongoDbDirectConnection       = rec.DirectConnection;
        MongoDbUseTls                 = rec.UseTls;
        MongoDbSendClientCertificates = rec.SendClientCertificates;
        MongoDbAllowShardAccess       = rec.AllowShardAccess;

        MongoDbSocketTimeout          = settings.MongoDbSocketTimeout;
        MongoDbServerSelectionTimeout = settings.MongoDbServerSelectionTimeout;
        MongoDbConnectTimeout         = settings.MongoDbConnectTimeout;
        MongoDbMinConnectionPoolSize  = settings.MongoDbMinConnectionPoolSize;
        MongoDbMaxConnectionPoolSize  = settings.MongoDbMaxConnectionPoolSize;
        MongoDbMaxConnectionIdleTime  = settings.MaxConnectionIdleTime;
        MongoDbMaxConnectionLifeTime  = settings.MaxConnectionLifeTime;
        MongoDbQueryTimeout           = settings.MongoDbQueryTimeout;
        MongoDbPingTimeoutSec         = settings.MongoDbPingTimeoutSec;
        MongoDbQueryBatchSize         = settings.MongoDbQueryBatchSize;
        MongoDbConnectionRetries      = settings.MongoDbConnectionRetries;
        MongoDbRetryTimeoutSec        = settings.MongoDbRetryTimeoutSec;
    }
}