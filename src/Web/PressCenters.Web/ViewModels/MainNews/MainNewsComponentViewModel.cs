namespace PressCenters.Web.ViewModels.MainNews
{
    using System.Collections.Generic;

    public class MainNewsComponentViewModel
    {
        public IEnumerable<MainNewsViewModel> MainNews { get; set; }

        // The sports sites' headlines, shown after the others under a heading of their own.
        public IEnumerable<MainNewsViewModel> SportNews { get; set; }
    }
}
