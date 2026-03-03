using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Backend.Models
{
    public class Entity
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();

        public double X { get; set; }

        public double Y { get; set; }

        public string Type { get; set; } = null!;

        public long UpdatedAt { get; set; }
    }
}
