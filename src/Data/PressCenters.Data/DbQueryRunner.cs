namespace PressCenters.Data
{
    using System;
    using System.Threading.Tasks;

    using Microsoft.EntityFrameworkCore;

    using PressCenters.Data.Common;

    public class DbQueryRunner : IDbQueryRunner
    {
        private static readonly TimeSpan MaintenanceTimeout = TimeSpan.FromMinutes(30);

        public DbQueryRunner(ApplicationDbContext context)
        {
            this.Context = context ?? throw new ArgumentNullException(nameof(context));
        }

        public ApplicationDbContext Context { get; set; }

        // Maintenance queries (index rebuilds, batched purges) run far longer than the default 30 seconds.
        public async Task RunQueryAsync(string query, params object[] parameters)
        {
            var timeout = this.Context.Database.GetCommandTimeout();
            this.Context.Database.SetCommandTimeout(MaintenanceTimeout);
            try
            {
                await this.Context.Database.ExecuteSqlRawAsync(query, parameters);
            }
            finally
            {
                this.Context.Database.SetCommandTimeout(timeout);
            }
        }

        public void Dispose()
        {
            this.Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                this.Context?.Dispose();
            }
        }
    }
}
