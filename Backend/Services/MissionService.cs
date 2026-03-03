using Backend.Models;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Backend.Services
{
    public class MissionService
    {
        private readonly IMongoCollection<Mission> _missionsCollection;

        public MissionService(IOptions<MissionDatabaseSettings> databaseSettings)
        {
            var mongoClient = new MongoClient(databaseSettings.Value.ConnectionString);
            var mongoDatabase = mongoClient.GetDatabase(databaseSettings.Value.DatabaseName);
            _missionsCollection = mongoDatabase.GetCollection<Mission>(databaseSettings.Value.MissionsCollectionName);
        }

        public async Task<Mission?> GetAsync(string id) =>
            await _missionsCollection.Find(x => x.Id == id).FirstOrDefaultAsync();

        // Optimized check: fetches only the Version field from DB using projections
        public async Task<long?> GetVersionAsync(string id)
        {
            var projection = Builders<Mission>.Projection.Include(x => x.Version);
            var mission = await _missionsCollection
                .Find(x => x.Id == id)
                .Project<Mission>(projection)
                .FirstOrDefaultAsync();

            return mission?.Version;
        }

        public async Task<Mission> CreateAsync(Mission newMission)
        {
            await _missionsCollection.InsertOneAsync(newMission);
            return newMission;
        }

        public async Task<long?> AddEntityAsync(string id, long expectedVersion, Entity newEntity)
        {
            var filter = Builders<Mission>.Filter.And(
                Builders<Mission>.Filter.Eq(x => x.Id, id),
                Builders<Mission>.Filter.Eq(x => x.Version, expectedVersion)
            );

            // Calculate the new version timestamp
            var newVersion = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            // Ensure the new version is strictly greater than the expected version
            // (in case multiple updates happen in the exact same millisecond).
            if (newVersion <= expectedVersion)
            {
                newVersion = expectedVersion + 1;
            }

            // Ensure the entity is stamped with exactly the same timestamp as the mission version
            newEntity.UpdatedAt = newVersion;

            var update = Builders<Mission>.Update
                .Push(x => x.Entities, newEntity)
                .Set(x => x.Version, newVersion);

            var result = await _missionsCollection.UpdateOneAsync(filter, update);

            return result.ModifiedCount > 0 ? newVersion : null;
        }

        // Optimized Delta Query using Aggregation Pipeline
        public async Task<List<Entity>> GetDeltaAsync(string id, long sinceTimestamp)
        {
            var results = await _missionsCollection.Aggregate()
                .Match(x => x.Id == id)
                .Unwind<Mission, UnwoundMission>(x => x.Entities)
                .Match(x => x.Entities.UpdatedAt > sinceTimestamp)
                .ReplaceRoot<Entity>("$Entities")
                .ToListAsync();

            return results;
        }

        // Helper class for MongoDB Unwind deserialization
        private class UnwoundMission
        {
            public string? Id { get; set; }
            public long Version { get; set; }
            public Entity Entities { get; set; } = null!;
        }
    }
}
