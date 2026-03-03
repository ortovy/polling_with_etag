using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using System.Collections.Generic;

namespace Backend.Models
{
    public class Mission
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }

        public string Name { get; set; } = null!;

        public List<Entity> Entities { get; set; } = new List<Entity>();

        // This acts as the ETag and optimistic concurrency token
        public long Version { get; set; } = 0;
    }
}
