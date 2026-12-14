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
using System.Net.Security;
using Microsoft.Extensions.Logging;
using Rms.Service.Bootstrap.Security;
using StaticLogging = Rms.Service.Bootstrap.Logging.Logging;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
[NonParallelizable]
internal class CertificateHelperLoggingTests
{
    [Test]
    public void WhenLoggerFactoryChangesThenCertificateHelperUsesCurrentFactory()
    {
        var originalFactory = StaticLogging.LoggerFactory;
        using var bootstrapFactory = new LoggerFactory();
        using var provider = new CapturingLoggerProvider();
        using var configuredFactory = LoggerFactory.Create(builder => builder.AddProvider(provider));

        try
        {
            StaticLogging.LoggerFactory = bootstrapFactory;
            CertificateHelper.CheckClientCertificateChain(null, null, SslPolicyErrors.RemoteCertificateNotAvailable);

            StaticLogging.LoggerFactory = configuredFactory;
            CertificateHelper.CheckClientCertificateChain(null, null, SslPolicyErrors.RemoteCertificateNotAvailable);

            Assert.That(provider.Messages, Has.Some.Contains("Reason=\"Check errors: RemoteCertificateNotAvailable\""));
        }
        finally
        {
            StaticLogging.LoggerFactory = originalFactory;
        }
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider, ILogger
    {
        public List<string> Messages { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, exception));

        public void Dispose() { }
    }
}
