namespace PressCenters.Services.Data.Search
{
    using System.IO;
    using System.Text.RegularExpressions;

    using Lucene.Net.Analysis;
    using Lucene.Net.Analysis.Bg;
    using Lucene.Net.Analysis.Core;
    using Lucene.Net.Analysis.Standard;
    using Lucene.Net.Util;

    /// <summary>
    /// Lucene's BulgarianAnalyzer (lower case, Bulgarian stop words, BulStem light stemming: "дронове" and "дрона" are
    /// both "дрон") over the text with every character that is not a letter or a digit replaced with a space and with
    /// the letters split from the digits, so that a number is found however it is written: "2026г." is "2026 г" ("г",
    /// like "ч", is a stop word) and "01.02.2026" is "01 02 2026" (the standard tokenizer would keep each as one token,
    /// and "2026" would miss them).
    /// </summary>
    public sealed class NewsSearchAnalyzer : Analyzer
    {
        public const LuceneVersion Version = LuceneVersion.LUCENE_48;

        private static readonly Regex SeparatorRegex = new Regex(
            @"[^\p{L}\p{M}\p{N}]+|(?<=[\p{L}\p{M}])(?=\p{N})|(?<=\p{N})(?=\p{L})",
            RegexOptions.Compiled);

        public static string Normalize(string text) =>
            string.IsNullOrEmpty(text) ? string.Empty : SeparatorRegex.Replace(text, " ");

        protected override TokenStreamComponents CreateComponents(string fieldName, TextReader reader)
        {
            var source = new StandardTokenizer(Version, reader);
            TokenStream result = new StandardFilter(Version, source);
            result = new LowerCaseFilter(Version, result);
            result = new StopFilter(Version, result, BulgarianAnalyzer.DefaultStopSet);
            result = new BulgarianStemFilter(result);
            return new TokenStreamComponents(source, result);
        }

        protected override TextReader InitReader(string fieldName, TextReader reader) =>
            new StringReader(Normalize(reader.ReadToEnd()));
    }
}
