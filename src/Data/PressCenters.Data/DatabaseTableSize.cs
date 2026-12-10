namespace PressCenters.Data
{
    public class DatabaseTableSize
    {
        public string Name { get; set; }

        public long Rows { get; set; }

        public long TotalMb { get; set; }

        public long UsedMb { get; set; }
    }
}
