namespace PressCenters.Data.Common
{
    using System;
    using System.Threading.Tasks;

    public interface IDbQueryRunner : IDisposable
    {
        /// <summary>
        /// Runs a maintenance query (no results) with a command timeout of 30 minutes.
        /// </summary>
        Task RunQueryAsync(string query, params object[] parameters);
    }
}
