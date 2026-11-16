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
using Rms.Risk.Mango.Interfaces;
using Rms.Service.Bootstrap.Security;

namespace Tests.Rms.Risk.Mango.Services;

[TestFixture]
internal class FileDownloadServiceTests
{
    [Test]
    public async Task PreparedDownloadUsesExistingEndpointAndCleansUpAbandonedFile()
    {
        var path = Path.GetTempFileName();
        try
        {
            var storage = new Mock<ITempFileStorage>();
            storage.Setup(x => x.GetTempFileName(nameof(FileDownloadService))).Returns(path);
            var passwords = new Mock<IPasswordManager>();
            passwords.Setup(x => x.EncryptPassword(path)).Returns("encrypted");
            var tokens = new Mock<ISingleUseTokenService>();
            tokens.Setup(x => x.GetSingleUseToken()).Returns("single-use");
            IFileDownloadService service = new FileDownloadService(storage.Object, passwords.Object, tokens.Object);
            using (var download = await service.Prepare(new byte[] { 1, 2, 3 }, "Pivots.zip"))
            {
                Assert.That(download.Url, Is.EqualTo("api/download/data/single-use/encrypted?fileName=Pivots.zip"));
                Assert.That(await File.ReadAllBytesAsync(path), Is.EqualTo(new byte[] { 1, 2, 3 }));
            }
            Assert.That(File.Exists(path), Is.False);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task FailedPreparationDeletesPartialFile()
    {
        var path = Path.GetTempFileName();
        try
        {
            var storage = new Mock<ITempFileStorage>();
            storage.Setup(x => x.GetTempFileName(nameof(FileDownloadService))).Returns(path);
            var service = new FileDownloadService(storage.Object, Mock.Of<IPasswordManager>(), Mock.Of<ISingleUseTokenService>());
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            await Assert.CatchAsync<OperationCanceledException>(() => service.Prepare(new byte[] { 1 }, "Pivots.zip", cancellation.Token));
            Assert.That(File.Exists(path), Is.False);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
