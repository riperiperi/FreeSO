namespace FSO.Files.FSO
{
    /// <summary>
    /// Archive save data redirect with signed hash.
    /// </summary>
    public class FSOArchiveSaveMetadata
    {
        public string url { get; set; }
        public string hash { get; set; }
        public string signature { get; set; }
        public long size { get; set; }
        public long extractedSize { get; set; }
        public string version { get; set; }
    }
}
