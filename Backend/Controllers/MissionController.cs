using Backend.Models;
using Backend.Services;
using Microsoft.AspNetCore.Mvc;

namespace Backend.Controllers
{
    [ApiController]
    [Route("missions")]
    public class MissionController : ControllerBase
    {
        private readonly MissionService _missionService;

        public MissionController(MissionService missionService)
        {
            _missionService = missionService;
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<Mission>> Get(string id)
        {
            // 1. Optimized Fast Path: Only fetch the Version from DB to see if we can return a 304 instantly
            if (Request.Headers.TryGetValue("If-None-Match", out var ifNoneMatch))
            {
                var currentVersion = await _missionService.GetVersionAsync(id);
                if (currentVersion is null)
                {
                    return NotFound();
                }

                var currentVersionStr = currentVersion.ToString();

                // If versions match, skip downloading the whole mission
                if (ifNoneMatch == $"\"{currentVersionStr}\"" || ifNoneMatch == currentVersionStr)
                {
                    return StatusCode(304); // Not Modified
                }
            }

            // 2. Slow Path: No ETag sent, or ETag was outdated. We actually need full mission data.
            var mission = await _missionService.GetAsync(id);

            if (mission is null)
            {
                return NotFound();
            }

            Response.Headers["ETag"] = $"\"{mission.Version}\"";
            return mission;
        }

        [HttpGet("{id}/delta")]
        public async Task<ActionResult<List<Entity>>> GetDelta(string id, [FromQuery] long since)
        {
            // 1. Get the current global ETag so the client knows what version this delta puts them at.
            var currentVersion = await _missionService.GetVersionAsync(id);
            if (currentVersion == null)
            {
                return NotFound();
            }

            // 2. Optimization: If they are already up to date, just return 304 instantly instead of aggregating.
            if (since >= currentVersion)
            {
                return StatusCode(304); // Not Modified
            }

            // 3. Get just the newly added/modified dots
            var deltaEntities = await _missionService.GetDeltaAsync(id, since);

            // 4. Return new ETags
            Response.Headers["ETag"] = $"\"{currentVersion}\"";
            return deltaEntities;
        }

        [HttpPost]
        public async Task<ActionResult<Mission>> Create(Mission newMission)
        {
            newMission.Version = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            await _missionService.CreateAsync(newMission);
            Response.Headers["ETag"] = $"\"{newMission.Version}\"";
            return CreatedAtAction(nameof(Get), new { id = newMission.Id }, newMission);
        }

        [HttpPost("{id}/entities")]
        public async Task<ActionResult> AddEntity(string id, [FromBody] Entity newEntity)
        {
            // Console.WriteLine($"[MissionController] Received POST for mission {id} with Entity {newEntity.Id}");
            if (!Request.Headers.TryGetValue("If-Match", out var ifMatch))
            {
                // Console.WriteLine("[MissionController] Missing If-Match header.");
                return BadRequest("If-Match header is required.");
            }

            var expectedVersionStr = ifMatch.ToString().Replace("\"", "").Replace("W/", "").Trim();
            // Console.WriteLine($"[MissionController] Parsed If-Match string: '{expectedVersionStr}'");
            if (!long.TryParse(expectedVersionStr, out var expectedVersion))
            {
                // Console.WriteLine("[MissionController] Failed to parse If-Match header as long.");
                return BadRequest($"Invalid If-Match header: {ifMatch}");
            }

            // Console.WriteLine($"[MissionController] Calling AddEntityAsync for var {expectedVersion}");
            var newVersion = await _missionService.AddEntityAsync(id, expectedVersion, newEntity);
            // Console.WriteLine($"[MissionController] AddEntityAsync returned: {newVersion}");

            if (newVersion is null)
            {
                return StatusCode(412, "Precondition Failed: Map updated by another user.");
            }

            // Return new ETag
            Response.Headers["ETag"] = $"\"{newVersion}\"";
            return Ok();
        }
    }
}
