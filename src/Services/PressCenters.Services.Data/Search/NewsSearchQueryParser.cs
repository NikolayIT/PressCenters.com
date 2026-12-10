namespace PressCenters.Services.Data.Search
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;

    using Lucene.Net.Analysis;
    using Lucene.Net.Analysis.TokenAttributes;
    using Lucene.Net.Index;
    using Lucene.Net.Search;

    /// <summary>
    /// Turns the text typed in the search box into a Lucene query. Every word must be in the title or the text of the
    /// news (in any of its forms, see <see cref="NewsSearchAnalyzer"/> and MinPrefixLength); "words in quotes" must be
    /// there as a phrase; a -word must not be there.
    /// </summary>
    public static class NewsSearchQueryParser
    {
        /// <summary>
        /// The words and phrases taken from one search; the rest are ignored.
        /// </summary>
        public const int MaxParts = 10;

        // The light stemmer does not give every form of a word the same stem: "конкуренция" is "конкуренц", but
        // "конкуренцията" and "конкуренции" are "конкуренци". So a word whose stem has at least this many letters also
        // matches the terms that start with that stem (without such a final "и"), as the search of DurjavenVestnik does.
        // Not a number: "2026" must not match "20261".
        private const int MinPrefixLength = 5;

        private const string Quotes = "\"„“”";

        private static readonly Regex PartRegex = new Regex(
            $@"(?<exclude>-)?(?:[{Quotes}](?<phrase>[^{Quotes}]*)[{Quotes}]?|(?<word>[^\s{Quotes}]+))",
            RegexOptions.Compiled);

        /// <summary>
        /// Null when the text has nothing to search for: it is empty, or only stop words and punctuation.
        /// </summary>
        public static Query Parse(string search, Analyzer analyzer)
        {
            ArgumentNullException.ThrowIfNull(analyzer);
            if (string.IsNullOrWhiteSpace(search))
            {
                return null;
            }

            var query = new BooleanQuery();
            var parts = 0;
            var required = 0;
            foreach (Match match in PartRegex.Matches(search))
            {
                var isPhrase = match.Groups["phrase"].Success;
                var terms = Analyze(analyzer, isPhrase ? match.Groups["phrase"].Value : match.Groups["word"].Value);
                if (terms.Count == 0)
                {
                    continue;
                }

                var exclude = match.Groups["exclude"].Success;
                query.Add(InTitleOrContent(terms), exclude ? Occur.MUST_NOT : Occur.MUST);
                required += exclude ? 0 : 1;
                if (++parts == MaxParts)
                {
                    break;
                }
            }

            if (parts == 0)
            {
                return null;
            }

            if (required == 0)
            {
                // Only exclusions: everything else.
                query.Add(new MatchAllDocsQuery(), Occur.MUST);
            }

            return query;
        }

        internal static List<(string Term, int Position)> Analyze(Analyzer analyzer, string text)
        {
            var terms = new List<(string Term, int Position)>();
            using var stream = analyzer.GetTokenStream(NewsSearchDocument.ContentField, text);
            var term = stream.AddAttribute<ICharTermAttribute>();
            var increment = stream.AddAttribute<IPositionIncrementAttribute>();
            stream.Reset();
            var position = -1;
            while (stream.IncrementToken())
            {
                // A removed stop word leaves a gap in the positions, as it does in the indexed text.
                position += increment.PositionIncrement;
                terms.Add((term.ToString(), position));
            }

            stream.End();
            return terms;
        }

        // One term, or the terms of a phrase or of a word the analyzer split ("2026г" is "2026 г", "COVID-19" is
        // "covid 19"), which must then stand next to each other.
        private static Query InTitleOrContent(IList<(string Term, int Position)> terms) =>
            new BooleanQuery
            {
                { InField(NewsSearchDocument.TitleField, terms), Occur.SHOULD },
                { InField(NewsSearchDocument.ContentField, terms), Occur.SHOULD },
            };

        private static Query InField(string field, IList<(string Term, int Position)> terms)
        {
            if (terms.Count == 1)
            {
                var stem = terms[0].Term;
                if (stem.Length < MinPrefixLength || !stem.All(char.IsLetter))
                {
                    return new TermQuery(new Term(field, stem));
                }

                return new PrefixQuery(new Term(field, stem.Length > MinPrefixLength && stem[^1] == 'и' ? stem[..^1] : stem));
            }

            var phrase = new PhraseQuery();
            foreach (var (term, position) in terms)
            {
                phrase.Add(new Term(field, term), position);
            }

            return phrase;
        }
    }
}
