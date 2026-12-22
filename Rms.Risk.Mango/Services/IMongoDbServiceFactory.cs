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
﻿using MongoDB.Bson;
using Rms.Risk.Mango.Interfaces;
using Rms.Risk.Mango.Pivot.Core;
using Rms.Risk.Mango.Pivot.Core.MongoDb;

namespace Rms.Risk.Mango.Services;

/// <summary>Creates pivot, administration, collection and audit services.</summary>
public interface  IMongoDbServiceFactory
{
    /// <summary>Gets a pivot service for a configured database and instance.</summary>
    IPivotTableDataSource CreatePivot(string database, string databaseInstance);
    /// <summary>Gets an audited administrator service for a configured database and user session.</summary>
    IMongoDbDatabaseAdminService CreateAdmin(string database, IUserSession session, string databaseInstance);
    /// <summary>Creates a BSON collection service.</summary>
    IMongoDbService<BsonDocument> Create(string database, string collection, string databaseInstance);
    /// <summary>Creates an audited administrator service using explicit connection configuration.</summary>
    IMongoDbDatabaseAdminService CreateAdmin(MongoDbConfigRecord config, string auditDatabase, IUserSession session, string instanceName);
    /// <summary>Gets an audit service for the specified database and instance.</summary>
    IAuditService CreateAudit(string auditDatabase, string databaseInstance);
}