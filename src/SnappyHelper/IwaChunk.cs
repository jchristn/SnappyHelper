namespace SnappyHelper
{
    public class IwaChunk
    {
        /// <summary>
        /// The chunk type (typically 0 for compressed chunks in IWA files)
        /// </summary>
        public byte Type { get; set; }

        /// <summary>
        /// The length of the chunk data (not including the 4-byte header)
        /// </summary>
        public int Length { get; set; }

        /// <summary>
        /// The raw compressed data
        /// </summary>
        public byte[] Data { get; set; }
    }
}
