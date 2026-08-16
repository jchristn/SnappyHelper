namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using SnappyHelper;
    using Touchstone.Core;

    /// <summary>
    /// Touchstone test suite descriptors for the SnappyHelper library. This project
    /// contains no console output; execution and reporting are the runner's responsibility.
    /// </summary>
    public static class SnappyHelperSuites
    {
        public static IReadOnlyList<TestSuiteDescriptor> All
        {
            get
            {
                return new List<TestSuiteDescriptor>
                {
                    CompressionSuite(),
                    ProtobufChunkSuite(),
                    ProtobufStreamSuite(),
                    IwaSuite()
                };
            }
        }

        #region Helpers

        private static byte[] Utf8(string value)
        {
            return Encoding.UTF8.GetBytes(value);
        }

        private static void AssertTrue(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        private static void AssertBytesEqual(byte[] expected, byte[] actual, string message)
        {
            if (expected == null || actual == null || !expected.SequenceEqual(actual))
                throw new Exception(message);
        }

        // Builds a raw, length-delimited protobuf stream from one or more messages.
        private static byte[] BuildProtobufStream(params byte[][] messages)
        {
            List<byte> buffer = new List<byte>();
            foreach (byte[] message in messages)
            {
                ProtobufChunk chunk = ProtobufChunk.Create(message);
                buffer.AddRange(chunk.ToByteArray());
            }
            return buffer.ToArray();
        }

        // Builds a minimal single-chunk IWA file whose (type 0) chunk contains the
        // Snappy-compressed payload. Header is 1 type byte + 3 little-endian length bytes.
        private static byte[] BuildIwaFile(byte[] rawPayload)
        {
            using SnappyWrapper snappy = new SnappyWrapper();
            byte[] compressed = snappy.Compress(rawPayload);

            List<byte> file = new List<byte>();
            file.Add(0x00); // type 0 = compressed chunk
            file.Add((byte)(compressed.Length & 0xFF));
            file.Add((byte)((compressed.Length >> 8) & 0xFF));
            file.Add((byte)((compressed.Length >> 16) & 0xFF));
            file.AddRange(compressed);
            return file.ToArray();
        }

        #endregion

        #region Compression

        public static TestSuiteDescriptor CompressionSuite()
        {
            return new TestSuiteDescriptor(
                suiteId: "Compression",
                displayName: "Snappy Compression",
                cases: new List<TestCaseDescriptor>
                {
                    new TestCaseDescriptor(
                        suiteId: "Compression",
                        caseId: "RoundTrip",
                        displayName: "Compress then decompress returns original bytes",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            byte[] original = Utf8("The quick brown fox jumps over the lazy dog.");
                            byte[] compressed = snappy.Compress(original);
                            byte[] decompressed = snappy.Decompress(compressed);
                            AssertBytesEqual(original, decompressed, "Round-trip bytes do not match");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "Compression",
                        caseId: "EmptyRoundTrip",
                        displayName: "Compress/decompress of empty array returns empty",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            byte[] compressed = snappy.Compress(Array.Empty<byte>());
                            byte[] decompressed = snappy.Decompress(compressed);
                            AssertTrue(decompressed.Length == 0, "Expected empty result");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "Compression",
                        caseId: "CompressNullThrows",
                        displayName: "Compress with null throws ArgumentNullException",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            try
                            {
                                snappy.Compress(null!);
                                throw new Exception("Should have thrown ArgumentNullException");
                            }
                            catch (ArgumentNullException) { }
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "Compression",
                        caseId: "DecompressNullThrows",
                        displayName: "Decompress with null throws ArgumentNullException",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            try
                            {
                                snappy.Decompress(null!);
                                throw new Exception("Should have thrown ArgumentNullException");
                            }
                            catch (ArgumentNullException) { }
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "Compression",
                        caseId: "IsSnappyCompressedTrue",
                        displayName: "IsSnappyCompressed is true for compressed data",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            byte[] compressed = snappy.Compress(Utf8("hello world hello world hello world"));
                            AssertTrue(snappy.IsSnappyCompressed(compressed), "Expected true for compressed data");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "Compression",
                        caseId: "IsSnappyCompressedFalseForNullOrEmpty",
                        displayName: "IsSnappyCompressed is false for null or empty",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            AssertTrue(!snappy.IsSnappyCompressed(null!), "Expected false for null");
                            AssertTrue(!snappy.IsSnappyCompressed(Array.Empty<byte>()), "Expected false for empty");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "Compression",
                        caseId: "IsSnappyCompressedFalseForGarbage",
                        displayName: "IsSnappyCompressed is false for invalid data",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            // A run of continuation bytes is not a decodable Snappy stream.
                            byte[] garbage = new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF };
                            AssertTrue(!snappy.IsSnappyCompressed(garbage), "Expected false for garbage");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "Compression",
                        caseId: "TryCompressSuccess",
                        displayName: "TryCompress succeeds and yields decompressible output",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            byte[] original = Utf8("payload for try-compress");
                            bool ok = snappy.TryCompress(original, out byte[] compressed);
                            AssertTrue(ok, "TryCompress should succeed");
                            AssertTrue(compressed != null && compressed.Length > 0, "Output should be non-empty");
                            AssertBytesEqual(original, snappy.Decompress(compressed!), "Round-trip mismatch");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "Compression",
                        caseId: "TryDecompressFailure",
                        displayName: "TryDecompress returns false for invalid data",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            byte[] garbage = new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF };
                            bool ok = snappy.TryDecompress(garbage, out byte[] result);
                            AssertTrue(!ok, "TryDecompress should fail on garbage");
                            AssertTrue(result == null, "Output should be null on failure");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "Compression",
                        caseId: "TryDecompressSuccess",
                        displayName: "TryDecompress succeeds and restores the original bytes",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            byte[] original = Utf8("payload for try-decompress round-trip");
                            byte[] compressed = snappy.Compress(original);
                            bool ok = snappy.TryDecompress(compressed, out byte[] result);
                            AssertTrue(ok, "TryDecompress should succeed on valid input");
                            AssertBytesEqual(original, result, "Round-trip mismatch");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "Compression",
                        caseId: "TryCompressFailureOnNull",
                        displayName: "TryCompress returns false and null output for null input",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            bool ok = snappy.TryCompress(null!, out byte[] result);
                            AssertTrue(!ok, "TryCompress should fail on null input");
                            AssertTrue(result == null, "Output should be null on failure");
                            return Task.CompletedTask;
                        })
                });
        }

        #endregion

        #region ProtobufChunk

        public static TestSuiteDescriptor ProtobufChunkSuite()
        {
            return new TestSuiteDescriptor(
                suiteId: "ProtobufChunk",
                displayName: "Protobuf Chunk Encoding",
                cases: new List<TestCaseDescriptor>
                {
                    new TestCaseDescriptor(
                        suiteId: "ProtobufChunk",
                        caseId: "CreateSetsLength",
                        displayName: "Create sets Length and single-byte varint for small message",
                        executeAsync: _ =>
                        {
                            byte[] message = Utf8("small");
                            ProtobufChunk chunk = ProtobufChunk.Create(message);
                            AssertTrue(chunk.Length == message.Length, "Length mismatch");
                            AssertTrue(chunk.LengthVarint.Length == 1, "Expected single-byte varint");
                            AssertBytesEqual(message, chunk.MessageData, "Message data mismatch");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "ProtobufChunk",
                        caseId: "LargeMessageMultiByteVarint",
                        displayName: "Create uses multi-byte varint for messages >= 128 bytes",
                        executeAsync: _ =>
                        {
                            byte[] message = new byte[200];
                            ProtobufChunk chunk = ProtobufChunk.Create(message);
                            AssertTrue(chunk.LengthVarint.Length == 2, "Expected two-byte varint for length 200");
                            AssertTrue(chunk.Length == 200, "Length mismatch");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "ProtobufChunk",
                        caseId: "TotalSize",
                        displayName: "TotalSize equals varint length plus message length",
                        executeAsync: _ =>
                        {
                            byte[] message = Utf8("total-size-check");
                            ProtobufChunk chunk = ProtobufChunk.Create(message);
                            AssertTrue(chunk.TotalSize == chunk.LengthVarint.Length + message.Length, "TotalSize mismatch");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "ProtobufChunk",
                        caseId: "ToByteArrayRoundTrip",
                        displayName: "ToByteArray produces an extractable single-chunk stream",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            byte[] message = Utf8("round-trip-message");
                            byte[] wire = ProtobufChunk.Create(message).ToByteArray();

                            List<ProtobufChunk> chunks = snappy.ExtractProtobufChunks(wire);
                            AssertTrue(chunks != null && chunks.Count == 1, "Expected exactly one chunk");
                            AssertBytesEqual(message, chunks![0].MessageData, "Extracted message mismatch");
                            return Task.CompletedTask;
                        })
                });
        }

        #endregion

        #region ProtobufStream

        public static TestSuiteDescriptor ProtobufStreamSuite()
        {
            return new TestSuiteDescriptor(
                suiteId: "ProtobufStream",
                displayName: "Protobuf Stream Extraction",
                cases: new List<TestCaseDescriptor>
                {
                    new TestCaseDescriptor(
                        suiteId: "ProtobufStream",
                        caseId: "IsProtobufStreamTrue",
                        displayName: "IsProtobufStream is true for a valid length-delimited stream",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            byte[] stream = BuildProtobufStream(Utf8("message-one"));
                            AssertTrue(snappy.IsProtobufStream(stream), "Expected true for valid stream");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "ProtobufStream",
                        caseId: "IsProtobufStreamFalseForNullOrEmpty",
                        displayName: "IsProtobufStream is false for null or empty",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            AssertTrue(!snappy.IsProtobufStream(null!), "Expected false for null");
                            AssertTrue(!snappy.IsProtobufStream(Array.Empty<byte>()), "Expected false for empty");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "ProtobufStream",
                        caseId: "IsProtobufStreamFalseForTruncated",
                        displayName: "IsProtobufStream is false when the length prefix exceeds the buffer",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            // Varint claims a 5-byte message but only 2 payload bytes follow.
                            byte[] truncated = new byte[] { 0x05, 0xAA, 0xBB };
                            AssertTrue(!snappy.IsProtobufStream(truncated), "Expected false for truncated stream");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "ProtobufStream",
                        caseId: "ExtractMultipleChunks",
                        displayName: "ExtractProtobufChunks returns every message in order",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            byte[] m1 = Utf8("first");
                            byte[] m2 = Utf8("second-message");
                            byte[] stream = BuildProtobufStream(m1, m2);

                            List<ProtobufChunk> chunks = snappy.ExtractProtobufChunks(stream);
                            AssertTrue(chunks != null && chunks.Count == 2, "Expected two chunks");
                            AssertBytesEqual(m1, chunks![0].MessageData, "First message mismatch");
                            AssertBytesEqual(m2, chunks[1].MessageData, "Second message mismatch");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "ProtobufStream",
                        caseId: "ExtractNullThrows",
                        displayName: "ExtractProtobufChunks with null throws ArgumentNullException",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            try
                            {
                                snappy.ExtractProtobufChunks(null!);
                                throw new Exception("Should have thrown ArgumentNullException");
                            }
                            catch (ArgumentNullException) { }
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "ProtobufStream",
                        caseId: "ExtractReturnsNullForMalformed",
                        displayName: "ExtractProtobufChunks returns null when no valid message can be read",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            // Varint declares a 10-byte message but the buffer is far too short,
                            // so no chunk can be extracted.
                            byte[] malformed = new byte[] { 0x0A, 0x01, 0x02 };
                            List<ProtobufChunk> chunks = snappy.ExtractProtobufChunks(malformed);
                            AssertTrue(chunks == null, "Expected null for malformed input with no valid chunks");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "ProtobufStream",
                        caseId: "DecompressProtobufStreamRoundTrip",
                        displayName: "DecompressProtobufStream extracts chunks from compressed input",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            byte[] m1 = Utf8("compressed-one");
                            byte[] m2 = Utf8("compressed-two");
                            byte[] compressed = snappy.Compress(BuildProtobufStream(m1, m2));

                            List<ProtobufChunk> chunks = snappy.DecompressProtobufStream(compressed);
                            AssertTrue(chunks != null && chunks.Count == 2, "Expected two chunks");
                            AssertBytesEqual(m1, chunks![0].MessageData, "First message mismatch");
                            AssertBytesEqual(m2, chunks[1].MessageData, "Second message mismatch");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "ProtobufStream",
                        caseId: "DecompressProtobufStreamNullThrows",
                        displayName: "DecompressProtobufStream with null throws ArgumentNullException",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            try
                            {
                                snappy.DecompressProtobufStream(null!);
                                throw new Exception("Should have thrown ArgumentNullException");
                            }
                            catch (ArgumentNullException) { }
                            return Task.CompletedTask;
                        })
                });
        }

        #endregion

        #region IWA

        public static TestSuiteDescriptor IwaSuite()
        {
            return new TestSuiteDescriptor(
                suiteId: "Iwa",
                displayName: "IWA File Processing",
                cases: new List<TestCaseDescriptor>
                {
                    new TestCaseDescriptor(
                        suiteId: "Iwa",
                        caseId: "LooksLikeIwaFileTrue",
                        displayName: "LooksLikeIwaFile is true for a well-formed IWA file",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            byte[] iwa = BuildIwaFile(BuildProtobufStream(Utf8("iwa-payload")));
                            AssertTrue(snappy.LooksLikeIwaFile(iwa), "Expected true for well-formed IWA");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "Iwa",
                        caseId: "LooksLikeIwaFileFalseForShort",
                        displayName: "LooksLikeIwaFile is false for null or short data",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            AssertTrue(!snappy.LooksLikeIwaFile(null!), "Expected false for null");
                            AssertTrue(!snappy.LooksLikeIwaFile(new byte[] { 0x00, 0x01 }), "Expected false for short data");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "Iwa",
                        caseId: "LooksLikeIwaFileFalseForNonIwa",
                        displayName: "LooksLikeIwaFile is false when the first chunk is not a compressed (type 0) chunk",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            // Well-formed 4-byte header + payload, but chunk type is 1 (not 0),
                            // so it should not be recognized as an IWA file.
                            byte[] nonIwa = new byte[] { 0x01, 0x02, 0x00, 0x00, 0xAA, 0xBB };
                            AssertTrue(!snappy.LooksLikeIwaFile(nonIwa), "Expected false for non-type-0 leading chunk");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "Iwa",
                        caseId: "ProcessIwaFileExtractsChunks",
                        displayName: "ProcessIwaFile decompresses chunks and extracts protobuf messages",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            byte[] m1 = Utf8("iwa-message-one");
                            byte[] m2 = Utf8("iwa-message-two");
                            byte[] iwa = BuildIwaFile(BuildProtobufStream(m1, m2));

                            List<ProtobufChunk> chunks = snappy.ProcessIwaFile(iwa);
                            AssertTrue(chunks != null && chunks.Count == 2, "Expected two protobuf messages");
                            AssertBytesEqual(m1, chunks![0].MessageData, "First message mismatch");
                            AssertBytesEqual(m2, chunks[1].MessageData, "Second message mismatch");
                            return Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "Iwa",
                        caseId: "ProcessIwaFileNullReturnsNull",
                        displayName: "ProcessIwaFile returns null for null or too-short data",
                        executeAsync: _ =>
                        {
                            using SnappyWrapper snappy = new SnappyWrapper();
                            AssertTrue(snappy.ProcessIwaFile(null!) == null, "Expected null for null input");
                            AssertTrue(snappy.ProcessIwaFile(new byte[] { 0x00 }) == null, "Expected null for short input");
                            return Task.CompletedTask;
                        })
                });
        }

        #endregion
    }
}
