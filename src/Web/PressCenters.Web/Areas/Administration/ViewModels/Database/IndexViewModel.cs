namespace PressCenters.Web.Areas.Administration.ViewModels.Database
{
    using System.Collections.Generic;

    using PressCenters.Data;

    public class IndexViewModel
    {
        public IList<DatabaseFileSize> Files { get; set; }

        public IList<DatabaseTableSize> Tables { get; set; }

        public string DriveName { get; set; }

        public long? DiskFreeBytes { get; set; }

        public long? DiskTotalBytes { get; set; }

        public long SearchIndexBytes { get; set; }

        public int NewsCount { get; set; }

        public int NewsWithoutImage { get; set; }

        public int NewsWithoutOriginalUrl { get; set; }

        public int NewsWithoutRemoteId { get; set; }
    }
}
