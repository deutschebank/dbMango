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
﻿namespace Rms.Risk.Mango.Services;

/// <summary>A connected user with a generated connection ID and UTC start time.</summary>
public class ConnectedUser : IConnectedUser
{
    /// <inheritdoc />
    public Guid     Id             { get; } = Guid.NewGuid();
    /// <inheritdoc />
    public DateTime ConnectedAtUtc { get; } = DateTime.UtcNow;


    /// <inheritdoc />
    public string Name { get; set; } = "anonymous";

    /// <inheritdoc />
    public override string ToString() => $"{ConnectedAtUtc:yyyy-MM-dd HH:mm:ss} {Name}";
}