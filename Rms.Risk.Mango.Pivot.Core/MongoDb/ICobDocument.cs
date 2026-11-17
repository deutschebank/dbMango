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
﻿namespace Rms.Risk.Mango.Pivot.Core.MongoDb;

/// <summary>MongoDB document associated with a close-of-business date and layer.</summary>
public interface ICobDocument : IMongoDbDocumentBase
{
    /// <summary>Gets or sets the document expiration time.</summary>
    DateTime        ExpireAt { get; set; }
    /// <summary>Gets or sets the layer name.</summary>
    string          Layer    { get; set; }
    /// <summary>Gets or sets the close-of-business date.</summary>
    public DateTime COB      { get; set; }

    /// <summary>Copies the identifier and close-of-business fields from another document.</summary>
    public void CopyFrom(ICobDocument other)
    {
        CopyFrom((IMongoDbDocumentBase)other);

        ExpireAt = other.ExpireAt;
        Layer    = other.Layer;
        COB      = other.COB;
    }
}