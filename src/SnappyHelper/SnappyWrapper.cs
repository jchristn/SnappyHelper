namespace SnappyHelper
{
    using System;
    using System.IO;
    using Snappier;

    public class SnappyWrapper : IDisposable
    {
        public SnappyWrapper()
        {
        }

        public bool IsSnappyCompressed(byte[] data)
        {
            if (data == null || data.Length == 0) return false;

            try
            {
                Snappy.DecompressToArray(data);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public byte[] Compress(byte[] data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            return Snappy.CompressToArray(data);
        }

        public byte[] Decompress(byte[] data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            return Snappy.DecompressToArray(data);
        }

        public bool TryCompress(byte[] dataIn, out byte[] dataOut)
        {
            try
            {
                dataOut = Compress(dataIn);
                return true;
            }
            catch (Exception)
            {
                dataOut = null;
                return false;
            }
        }

        public bool TryDecompress(byte[] dataIn, out byte[] dataOut)
        {
            try
            {
                dataOut = Decompress(dataIn);
                return true;
            }
            catch (Exception)
            {
                dataOut = null;
                return false;
            }
        }

        /// <summary>
        /// Takes a Snappy compressed stream containing multiple protobuf messages and returns each message as a ProtobufChunk.
        /// Each protobuf message in the stream is prefixed with its length in a varint format.
        /// </summary>
        /// <param name="compressedData">The Snappy compressed data containing protobuf messages</param>
        /// <returns>List of individual protobuf chunks</returns>
        public List<ProtobufChunk> DecompressProtobufStream(byte[] compressedData)
        {
            if (compressedData == null)
                throw new ArgumentNullException(nameof(compressedData));

            // Decompress the entire stream first
            byte[] decompressedData = Decompress(compressedData);
            return ExtractProtobufChunks(decompressedData);
        }

        public bool IsProtobufStream(byte[] data)
        {
            if (data == null || data.Length == 0)
                return false;

            try
            {
                // Try to read at least one valid protobuf message
                int position = 0;
                int messageLength;
                int varintLength = ReadVarint(data, position, out messageLength);

                // Verify we can read a varint and the claimed message length makes sense
                return varintLength > 0 &&
                       messageLength > 0 &&
                       (position + varintLength + messageLength) <= data.Length;
            }
            catch
            {
                return false;
            }
        }

        public List<ProtobufChunk> ExtractProtobufChunks(byte[] data)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));

            var chunks = new List<ProtobufChunk>();
            int position = 0;

            while (position < data.Length)
            {
                try
                {
                    // Read the varint length prefix
                    int messageLength;
                    int varintLength = ReadVarint(data, position, out messageLength);
                    if (varintLength == 0 || messageLength <= 0)
                    {
                        Console.WriteLine($"| Invalid varint at position {position}");
                        break;
                    }

                    // Extract the varint bytes
                    byte[] varintBytes = new byte[varintLength];
                    Array.Copy(data, position, varintBytes, 0, varintLength);

                    // Ensure we have enough bytes left
                    int messageStart = position + varintLength;
                    if (messageStart + messageLength > data.Length)
                    {
                        Console.WriteLine($"| Message length {messageLength} exceeds remaining data at position {position}");
                        break;
                    }

                    // Extract the protobuf message
                    byte[] message = new byte[messageLength];
                    Array.Copy(data, messageStart, message, 0, messageLength);

                    chunks.Add(new ProtobufChunk
                    {
                        LengthVarint = varintBytes,
                        Length = messageLength,
                        MessageData = message
                    });

                    position = messageStart + messageLength;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"| Error extracting protobuf message at position {position}: {ex.Message}");
                    break;
                }
            }

            if (chunks.Count > 0)
            {
                Console.WriteLine($"| Successfully extracted {chunks.Count} protobuf messages");
            }

            return chunks.Count > 0 ? chunks : null;
        }

        private int ReadVarint(byte[] data, int position, out int value)
        {
            value = 0;
            int shift = 0;
            int bytesRead = 0;

            while (position < data.Length && bytesRead < 5) // Max 5 bytes for 32-bit value
            {
                byte b = data[position + bytesRead];
                bytesRead++;

                value |= (b & 0x7F) << shift;
                if ((b & 0x80) == 0) return bytesRead;

                shift += 7;
            }

            // If we read 5 bytes but still haven't found end of varint
            if (bytesRead == 5)
            {
                Console.WriteLine("| Invalid varint: exceeds 32 bits");
                return 0;
            }

            return 0; // Reached end of data without completing varint
        }

        /// <summary>
        /// Process an IWA file, extracting and decompressing chunks, then parsing protobuf messages
        /// </summary>
        public List<ProtobufChunk> ProcessIwaFile(byte[] data)
        {
            if (data == null || data.Length < 4)
            {
                Console.WriteLine("| Invalid data: null or too short");
                return null;
            }

            Console.WriteLine($"| Processing IWA file of length: {data.Length}");
            var decompressedChunks = new List<byte[]>();
            int position = 0;

            // Extract and decompress each chunk
            int chunkCount = 0;
            while (position + 4 <= data.Length)
            {
                IwaChunk chunk = ReadIwaChunk(data, ref position);
                if (chunk == null)
                {
                    Console.WriteLine($"| Failed to read chunk at position {position}");
                    break;
                }

                chunkCount++;
                Console.WriteLine($"| Found chunk {chunkCount}: Type={chunk.Type}, Length={chunk.Length}");

                // Decompress the chunk data
                try
                {
                    byte[] decompressed = Decompress(chunk.Data);
                    Console.WriteLine($"| Decompressed chunk {chunkCount} from {chunk.Length} to {decompressed.Length} bytes");
                    decompressedChunks.Add(decompressed);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"| Failed to decompress chunk {chunkCount}: {ex.Message}");
                    return null;
                }
            }

            if (decompressedChunks.Count == 0)
            {
                Console.WriteLine("| No valid chunks found");
                return null;
            }

            // Process all decompressed chunks for protobuf messages
            var allProtobufChunks = new List<ProtobufChunk>();
            for (int i = 0; i < decompressedChunks.Count; i++)
            {
                var decompressedData = decompressedChunks[i];
                Console.WriteLine($"| Checking chunk {i + 1} for protobuf messages...");

                if (IsProtobufStream(decompressedData))
                {
                    var chunks = ExtractProtobufChunks(decompressedData);
                    if (chunks != null)
                    {
                        Console.WriteLine($"| Found {chunks.Count} protobuf messages in chunk {i + 1}");
                        allProtobufChunks.AddRange(chunks);
                    }
                    else
                    {
                        Console.WriteLine($"| No protobuf messages found in chunk {i + 1}");
                    }
                }
                else
                {
                    Console.WriteLine($"| Chunk {i + 1} does not appear to be a protobuf stream");
                }
            }

            if (allProtobufChunks.Count == 0)
            {
                Console.WriteLine("| No protobuf messages found in any chunk");
                return null;
            }

            Console.WriteLine($"| Total protobuf messages found: {allProtobufChunks.Count}");
            return allProtobufChunks;
        }

        /// <summary>
        /// Reads a single IWA chunk from the data starting at the given position
        /// </summary>
        private IwaChunk ReadIwaChunk(byte[] data, ref int position)
        {
            if (position + 4 > data.Length)
                return null;

            // Read the 4-byte header
            byte type = data[position];
            int length = (data[position + 1] | (data[position + 2] << 8) | (data[position + 3] << 16));
            position += 4;

            // Validate chunk
            if (position + length > data.Length || length <= 0)
            {
                Console.WriteLine($"| Invalid chunk length {length} at position {position}");
                return null;
            }

            // Extract chunk data
            byte[] chunkData = new byte[length];
            Array.Copy(data, position, chunkData, 0, length);
            position += length;

            return new IwaChunk
            {
                Type = type,
                Length = length,
                Data = chunkData
            };
        }

        /// <summary>
        /// Checks if the file appears to be in IWA format
        /// </summary>
        public bool LooksLikeIwaFile(byte[] data)
        {
            if (data == null || data.Length < 4)
                return false;

            try
            {
                // Check first chunk
                int position = 0;
                IwaChunk chunk = ReadIwaChunk(data, ref position);

                // Verify it's a compressed chunk (type 0) and has reasonable length
                return chunk != null &&
                       chunk.Type == 0 &&
                       chunk.Length > 0 &&
                       chunk.Length < data.Length;
            }
            catch
            {
                return false;
            }
        }

        public void Dispose()
        {
        }
    }
}