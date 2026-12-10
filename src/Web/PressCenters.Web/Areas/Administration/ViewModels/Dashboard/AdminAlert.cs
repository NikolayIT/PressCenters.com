namespace PressCenters.Web.Areas.Administration.ViewModels.Dashboard
{
    public class AdminAlert
    {
        public AdminAlert(string level, string text, string controller)
        {
            this.Level = level;
            this.Text = text;
            this.Controller = controller;
        }

        /// <summary>
        /// Gets the Bootstrap alert level: danger, warning or secondary.
        /// </summary>
        public string Level { get; }

        public string Text { get; }

        /// <summary>
        /// Gets the administration page with the details.
        /// </summary>
        public string Controller { get; }
    }
}
