namespace Backend.Models
{
    public class MissionDatabaseSettings
    {
        public string ConnectionString { get; set; } = null!;

        public string DatabaseName { get; set; } = null!;

        public string MissionsCollectionName { get; set; } = null!;
    }
}
