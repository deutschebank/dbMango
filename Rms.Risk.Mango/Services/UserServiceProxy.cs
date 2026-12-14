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
﻿using Rms.Risk.Mango.Interfaces;
using Rms.Service.Bootstrap.Security;
using System.Security.Claims;

namespace Rms.Risk.Mango.Services
{
    /// <summary>Adapts the bootstrap user service to the application user interface.</summary>
    /// <param name="_userService">Underlying bootstrap user service.</param>
    public class UserServiceProxy(UserService _userService) : IUserService
    {
        /// <inheritdoc />
        public ClaimsPrincipal GetUser()
        {
            return _userService.GetUser();
        }

        /// <inheritdoc />
        public bool IsAuthenticated => _userService.IsAuthenticated;

        /// <inheritdoc />
        public string GetEmail()
        {
            return _userService.GetEmail();
        }

        /// <inheritdoc />
        public string? Get(string claimType)
        {
            return _userService.Get(claimType);
        }

        /// <inheritdoc />
        public Task<UserTokens?> GetTokens()
        {
            return _userService.GetTokens();
        }
    }
}
