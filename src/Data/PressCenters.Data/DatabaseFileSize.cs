namespace PressCenters.Data
{
    public class DatabaseFileSize
    {
        public string Name { get; set; }

        /// <summary>
        /// Gets or sets ROWS (data) or LOG.
        /// </summary>
        public string Type { get; set; }

        public string PhysicalName { get; set; }

        public long SizeMb { get; set; }

        public long UsedMb { get; set; }
    }
}
