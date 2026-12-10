namespace PressCenters.Services.Data.Search
{
    using System;
    using System.Globalization;
    using System.Linq;

    using AngleSharp.Dom;
    using AngleSharp.Html.Parser;

    using Lucene.Net.Documents;
    using Lucene.Net.Index;

    using LuceneDocument = Lucene.Net.Documents.Document;

    /// <summary>
    /// The Lucene document of a news: its id (stored; the key of updates and deletes), the sort values, its ModifiedOn
    /// and the analyzed title and text. No text is stored: the results are read from the database by id.
    /// </summary>
    public static class NewsSearchDocument
    {
        public const string IdField = "id";

        public const string SortIdField = "sort_id";

        public const string CreatedOnField = "created_on";

        /// <summary>
        /// News.ModifiedOn (ticks, 0 for none), which the hourly reconcile compares with the database.
        /// </summary>
        public const string ModifiedOnField = "modified_on";

        public const string TitleField = "title";

        public const string ContentField = "content";

        public static LuceneDocument Create(NewsSearchItem news)
        {
            ArgumentNullException.ThrowIfNull(news);
            return new LuceneDocument
            {
                new StringField(IdField, news.Id.ToString(CultureInfo.InvariantCulture), Field.Store.YES),
                new NumericDocValuesField(SortIdField, news.Id),
                new NumericDocValuesField(CreatedOnField, news.CreatedOn.Ticks),
                new NumericDocValuesField(ModifiedOnField, news.ModifiedOn?.Ticks ?? 0),
                new TextField(TitleField, news.Title ?? string.Empty, Field.Store.NO),
                new TextField(ContentField, GetText(news.Content), Field.Store.NO),
            };
        }

        public static Term IdTerm(int id) => new Term(IdField, id.ToString(CultureInfo.InvariantCulture));

        /// <summary>
        /// The text of the HTML content: its text nodes joined with spaces. Element.TextContent would glue the text of
        /// adjacent paragraphs and table cells into one word ("<td>София</td><td>Пловдив</td>" is "СофияПловдив").
        /// </summary>
        public static string GetText(string html)
        {
            if (string.IsNullOrWhiteSpace(html))
            {
                return string.Empty;
            }

            var document = new HtmlParser().ParseDocument($"<html><body>{html}</body></html>");
            var texts = document.Body.Descendants<IText>()
                .Where(x => x.ParentElement?.LocalName is not ("script" or "style"))
                .Select(x => x.Data);
            return string.Join(" ", texts);
        }
    }
}
