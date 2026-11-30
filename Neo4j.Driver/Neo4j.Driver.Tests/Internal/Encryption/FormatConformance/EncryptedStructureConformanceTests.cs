// Copyright (c) "Neo4j"
// Neo4j Sweden AB [https://neo4j.com]
// 
// Licensed under the Apache License, Version 2.0 (the "License").
// You may not use this file except in compliance with the License.
// You may obtain a copy of the License at
// 
//     http://www.apache.org/licenses/LICENSE-2.0
// 
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

#nullable enable

using Neo4j.Driver.Internal.Protocol;
using System.Collections.Generic;
using FluentAssertions;
using Neo4j.Driver.Internal;
using Neo4j.Driver.Internal.Encryption;
using Neo4j.Driver.Internal.IO;
using Xunit;

namespace Neo4j.Driver.Tests.Internal.Encryption.FormatConformance;

public class EncryptedStructureConformanceTests
{
    private readonly EncryptedStructureCodec _subject = new(
        new MessageFormatFactory(TestDriverContext.MockContext),
        new PackStreamMemorySerializer(new PackStreamReaderWriterFactory()));

    // A minimal, fully hand-computed structure so every byte below is unambiguous
    // (empty metadata sidesteps map key-ordering, a single-byte CipherOutput sidesteps
    // the Bytes8/16/32 threshold).
    internal static EncryptedStructure KnownAnswerStructure()
    {
        return new(
            ProfileType: "ENVELOPE",
            ProfileVersion: 1,
            ProfileName: "env",
            CipherOutput: [0xFF],
            TypeName: "Int",
            TypeSerializationSchemeMajor: 6,
            TypeSerializationSchemeMinor: 0,
            Metadata: new Dictionary<string, object>());
    }

    internal static readonly byte[] KnownAnswerBytes =
    [
        0xB8, 0x65, // struct header: TinyStruct[8], Encrypted signature
        0x88, 0x45, 0x4E, 0x56, 0x45, 0x4C, 0x4F, 0x50, 0x45, // profileType = "ENVELOPE" (TinyString[8])
        0x01, // profileVersion = 1
        0x83, 0x65, 0x6E, 0x76, // profileName = "env" (TinyString[3])
        0xCC, 0x01, 0xFF, // cipherOutput = [0xFF] (Bytes8[1])
        0x83, 0x49, 0x6E, 0x74, // typeName = "Int" (TinyString[3])
        0x06, // typeSerializationSchemeMajor = 6
        0x00, // typeSerializationSchemeMinor = 0
        0xA0 // metadata = {} (TinyMap[0])
    ];

    [Fact]
    public void Encode_ProducesTheExactKnownAnswerByteSequence()
    {
        var bytes = _subject.Encode(KnownAnswerStructure());

        bytes.Should().Equal(KnownAnswerBytes);
    }

    [Fact]
    public void Decode_ParsesTheExactKnownAnswerByteSequence()
    {
        var result = _subject.Decode(KnownAnswerBytes);

        result.Should()
            .BeEquivalentTo(KnownAnswerStructure(), opt => opt.ComparingByMembers<EncryptedStructure>());
    }
}
