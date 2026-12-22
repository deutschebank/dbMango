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
using Microsoft.AspNetCore.Authorization;
using Novell.Directory.Ldap;
using Rms.Risk.Mango.Interfaces;
using Rms.Risk.Mango.Services.Context;
using Rms.Service.Bootstrap.Security;
// ReSharper disable InconsistentNaming

namespace Rms.Risk.Mango.Services.Security;

/// <summary>Requires administrator access to a database.</summary>
public class AdminAccessRequirement : IAuthorizationRequirement;
/// <summary>Requires read access to a database.</summary>
public class ReadAccessRequirement  : IAuthorizationRequirement;
/// <summary>Requires write access to a database.</summary>
public class WriteAccessRequirement : IAuthorizationRequirement;

/// <summary>Authorizes database administrator access using configured LDAP groups.</summary>
/// <param name="_databases">Database configuration service.</param>
/// <param name="_ldap">LDAP group membership checker.</param>
public class AdminAuthorizationHandler(IDatabaseConfigurationService _databases, LdapChecker _ldap) 
    : AuthorizationHandler<AdminAccessRequirement, string>
{
    /// <inheritdoc />
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        AdminAccessRequirement      requirement,
        string /*database name*/    resource)
    {
        using var cts = new CancellationTokenSource(DatabaseConfigurationService.DefaultTimeout);
        var error = await HandleRequirement(
            _databases, 
            _ldap, 
            context.User, 
            resource, 
            x => x.Admin,
            cts.Token
            );

        if (error == null)
            context.Succeed(requirement);
        else
            context.Fail(new(this, error));
    }
        

    /// <summary>Checks a configured database LDAP group and returns an error message on denial.</summary>
    public static async Task<string?> HandleRequirement(
        IDatabaseConfigurationService config,
        LdapChecker               ldap,
        ClaimsPrincipal user,
        string database,
        Func<DatabasesConfig.DatabaseConfig.LdapGroups, string> getAcl,
        CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(database))
            return null;

        if (!config.Databases.TryGetValue(database, out var conf))
            return $"Database {database} is not configured";

        var requiredGroup = getAcl(conf.Groups);

        if (string.IsNullOrWhiteSpace(requiredGroup))
            return null;

        try
        {
            var success = await ldap.IsGroupMember(UserService.GetEmail(user), requiredGroup, token);

            return success
                    ? null
                    : $"To access database {database} user should be a member of the group: {requiredGroup}"
                ;
        }
        catch (LdapException ex)
        {
            return $"To access database {database} user should be a member of the group: {requiredGroup}. Exception: {ex.LdapErrorMessage}";
        }
        catch (Exception ex)
        {
            return $"To access database {database} user should be a member of the group: {requiredGroup}. Exception: {ex.Message}";
        }
    }
}

/// <summary>Authorizes write access through administrator or read-write group membership.</summary>
/// <param name="_databases">Database configuration service.</param>
/// <param name="_ldap">LDAP group membership checker.</param>
public class ReadWriteAuthorizationHandler(IDatabaseConfigurationService _databases, LdapChecker _ldap)
    : AuthorizationHandler<WriteAccessRequirement, string>
{
    /// <inheritdoc />
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        WriteAccessRequirement      requirement,
        string /*database name*/    resource)
    {
        using var cts = new CancellationTokenSource(DatabaseConfigurationService.DefaultTimeout);
        var error = await AdminAuthorizationHandler.HandleRequirement(
            _databases, 
            _ldap, 
            context.User, 
            resource, 
            x => x.Admin,
            cts.Token
        );

        if (error == null)
        {
            context.Succeed(requirement);
            return;
        }
        
        error = await AdminAuthorizationHandler.HandleRequirement(
            _databases, 
            _ldap, 
            context.User, 
            resource, 
            x => x.ReadWrite,
            cts.Token
        );

        if (error == null)
            context.Succeed(requirement);
        else
            context.Fail(new(this, error));
    }
}

/// <summary>Authorizes read access using configured database LDAP groups.</summary>
/// <param name="_databases">Database configuration service.</param>
/// <param name="_ldap">LDAP group membership checker.</param>
public class ReadOnlyAuthorizationHandler(IDatabaseConfigurationService _databases, LdapChecker _ldap)
    : AuthorizationHandler<ReadAccessRequirement, string>
{
    /// <inheritdoc />
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ReadAccessRequirement       requirement,
        string /*database name*/    resource)
    {
        using var cts = new CancellationTokenSource(DatabaseConfigurationService.DefaultTimeout);

        var error = await AdminAuthorizationHandler.HandleRequirement(
            _databases, 
            _ldap, 
            context.User, 
            resource, 
            x => x.ReadWrite, 
            cts.Token);

        if (error == null)
        {
            context.Succeed(requirement);
            return;
        }

        error = await AdminAuthorizationHandler.HandleRequirement(
            _databases, 
            _ldap, 
            context.User, 
            resource, 
            x => x.Admin,
            cts.Token
        );

        if (error == null)
        {
            context.Succeed(requirement);
            return;
        }
        
        error = await AdminAuthorizationHandler.HandleRequirement(
            _databases, 
            _ldap, 
            context.User, 
            resource, 
            x => x.ReadOnly,
            cts.Token
        );

        if (error == null)
            context.Succeed(requirement);
        else
            context.Fail(new(this, error));
    }
}
