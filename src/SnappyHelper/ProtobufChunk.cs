namespace SnappyHelper
{
    /// <summary>
    /// Represents a single protobuf chunk in a stream.
    /// </summary>
    public class ProtobufChunk
    {
        /// <summary>
        /// The length of the message encoded as a varint
        /// </summary>
        public byte[] LengthVarint { get; set; }

        /// <summary>
        /// The decoded length value from the varint
        /// </summary>
        public int Length { get; set; }

        /// <summary>
        /// The actual protobuf message data
        /// </summary>
        public byte[] MessageData { get; set; }

        /// <summary>
        /// Total size of the chunk (varint length + message data)
        /// </summary>
        public int TotalSize => LengthVarint.Length + MessageData.Length;

        /// <summary>
        /// Creates a new ProtobufChunk from a message, automatically calculating the varint length
        /// </summary>
        public static ProtobufChunk Create(byte[] message)
        {
            var chunk = new ProtobufChunk
            {
                MessageData = message,
                Length = message.Length,
                LengthVarint = EncodeVarint(message.Length)
            };
            return chunk;
        }

        /// <summary>
        /// Encodes an integer as a varint byte array
        /// </summary>
        private static byte[] EncodeVarint(int value)
        {
            var bytes = new List<byte>();

            while (value > 0)
            {
                byte b = (byte)(value & 0x7F);
                value >>= 7;

                if (value > 0)
                    b |= 0x80;

                bytes.Add(b);
            }

            return bytes.ToArray();
        }

        /// <summary>
        /// Converts the chunk to its wire format byte array
        /// </summary>
        public byte[] ToByteArray()
        {
            var result = new byte[TotalSize];
            LengthVarint.CopyTo(result, 0);
            MessageData.CopyTo(result, LengthVarint.Length);
            return result;
        }
    }
}
