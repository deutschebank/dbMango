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
﻿namespace Rms.Service.Bootstrap.Security;

/// <summary>Encrypts and decrypts passwords and file contents.</summary>
public interface IPasswordManager
{
    /// <summary>Gets whether certificate-based encryption is configured.</summary>
    bool Enabled { get; }

    /// <summary>Decrypts a protected password or resolves its configured file reference.</summary>
    string DecryptPassword( string encryptedPassword );
    /// <summary>Protects a clear-text password.</summary>
    string EncryptPassword( string clearTextPassword );

    /// <summary>Decrypts protected text file contents.</summary>
    string DecryptFileContents( string encryptedFileContents );
    /// <summary>Protects text file contents.</summary>
    string EncryptFileContents( string clearTextFileContents );
        
    /// <summary>Protects binary file contents as a string.</summary>
    string  EncryptBinaryFileContents( byte[] binaryFileContents );
    /// <summary>Decrypts protected binary file contents.</summary>
    byte [] DecryptBinaryFileContents( string encryptedFileContents );
}