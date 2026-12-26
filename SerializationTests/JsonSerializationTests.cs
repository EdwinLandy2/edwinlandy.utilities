// Copyright (C) 2014-2026 Edwin Landy
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
//
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program.  If not, see <http://www.gnu.org/licenses/>.

using System.Text.Json;
using EdwinLandy.Utilities.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EdwinLandy.Utilities.Serialization.Tests;

[TestClass]
public sealed class JsonSerializationTests
{
    public enum SampleStatus
    {
        Active,
        Rotated,
    }

    public sealed record SamplePayload(string Name, int Version, SampleStatus Status, byte[] Data);

    private static SamplePayload CreateSample() =>
        new("SampleItem", 3, SampleStatus.Rotated, [1, 2, 3, 4, 5]);

    [TestMethod]
    public void RoundTrip_BytesUtf8AndBase64_Succeeds()
    {
        SamplePayload expected = CreateSample();

        byte[] bytes = Json<SamplePayload>.GetBytes(expected);
        SamplePayload fromBytes = Json<SamplePayload>.FromBytes(bytes);

        string utf8 = Json<SamplePayload>.GetUtf8String(expected);
        SamplePayload fromUtf8 = Json<SamplePayload>.FromUtf8String(utf8);

        string base64 = Json<SamplePayload>.GetBase64String(expected);
        SamplePayload fromBase64 = Json<SamplePayload>.FromBase64String(base64);

        Assert.Contains("\"name\":", utf8);
        Assert.Contains("\"Rotated\"", utf8);
        AssertPayloadsEqual(expected, fromBytes);
        AssertPayloadsEqual(expected, fromUtf8);
        AssertPayloadsEqual(expected, fromBase64);
    }

    [TestMethod]
    public async Task RoundTrip_StreamAndFile_SyncAndAsync_Succeeds()
    {
        SamplePayload expected = CreateSample();

        using (MemoryStream syncStream = new())
        {
            Json<SamplePayload>.ToStream(expected, syncStream);
            Assert.AreEqual(0, syncStream.Position);
            SamplePayload fromSyncStream = Json<SamplePayload>.FromStream(syncStream);
            AssertPayloadsEqual(expected, fromSyncStream);
        }

        using (MemoryStream asyncStream = new())
        {
            await Json<SamplePayload>.ToStreamAsync(expected, asyncStream);
            Assert.AreEqual(0, asyncStream.Position);
            SamplePayload fromAsyncStream = await Json<SamplePayload>.FromStreamAsync(asyncStream);
            AssertPayloadsEqual(expected, fromAsyncStream);
        }

        string tempFile = Path.Combine(Path.GetTempPath(), $"json-test-{Guid.NewGuid():N}.json");
        try
        {
            Json<SamplePayload>.ToFile(expected, tempFile);
            SamplePayload fromSyncFile = Json<SamplePayload>.FromFile(tempFile);
            AssertPayloadsEqual(expected, fromSyncFile);

            await Json<SamplePayload>.ToFileAsync(expected, tempFile);
            SamplePayload fromAsyncFile = await Json<SamplePayload>.FromFileAsync(tempFile);
            AssertPayloadsEqual(expected, fromAsyncFile);
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }

    [TestMethod]
    public void FromUtf8String_NullLiteral_ThrowsJsonException()
    {
        Assert.ThrowsExactly<JsonException>(() => Json<SamplePayload>.FromUtf8String("null"));
    }

    private static void AssertPayloadsEqual(SamplePayload expected, SamplePayload actual)
    {
        Assert.AreEqual(expected.Name, actual.Name);
        Assert.AreEqual(expected.Version, actual.Version);
        Assert.AreEqual(expected.Status, actual.Status);
        CollectionAssert.AreEqual(expected.Data, actual.Data);
    }
}
