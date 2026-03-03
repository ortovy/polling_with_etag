import React, { useState, useEffect, useRef } from 'react';
import axios from 'axios';
import { v4 as uuidv4 } from 'uuid';
import './App.css';

const API_BASE = 'http://localhost:8080/missions';

export interface Entity {
  id: string;
  x: number;
  y: number;
  type: string;
}

export interface Mission {
  id: string;
  name: string;
  entities: Entity[];
  version: number;
}

// React.memo ensuring the incredibly fast re-rendering
const MemoizedEntity = React.memo(({ entity }: { entity: Entity }) => {
  return (
    <div
      className="dot"
      style={{ left: entity.x - 5, top: entity.y - 5 }}
      title={`id: ${entity.id}`}
    />
  );
});

function App() {
  const [mission, setMission] = useState<Mission | null>(null);
  const [missionId, setMissionId] = useState<string>('');
  const [currentETag, setCurrentETag] = useState<string | null>(null);
  // We still keep a ref for interval hooks that need the absolute latest without stalling the effect dependencies:
  const eTagRef = useRef<string | null>(null);

  const updateETag = (newETag: string | null) => {
    eTagRef.current = newETag;
    setCurrentETag(newETag);
  };

  // Initialize mission selection
  const handleCreateMission = async () => {
    try {
      const response = await axios.post(API_BASE, {
        name: `Mission-${uuidv4().slice(0, 4)}`,
        entities: []
      });
      setMission(response.data);
      setMissionId(response.data.id);
      const returnedETag = response.headers['etag'] || response.headers['Etag'] || response.headers['ETag'];
      updateETag(returnedETag ? returnedETag.replace(/"/g, '') : null);
    } catch (e) {
      console.error('Error creating mission', e);
    }
  };

  const handleFetchMission = async (isManualSync = false) => {
    if (!missionId) return;

    try {
      const headers: Record<string, string> = {};
      const endpoint = (eTagRef.current && !isManualSync)
        ? `${API_BASE}/${missionId}/delta?since=${eTagRef.current}`
        : `${API_BASE}/${missionId}`;

      // We still pass If-None-Match so the backend instant-aborts if we send a delta request with an ETag we already have
      if (eTagRef.current && !isManualSync) {
        headers['If-None-Match'] = eTagRef.current;
      }

      const response = await axios.get(endpoint, {
        headers,
      });

      if (response.status === 200) {
        const returnedETag = response.headers['etag'] || response.headers['Etag'] || response.headers['ETag'];

        // If it was a delta request, we merge. Otherwise, we cleanly replace the map.
        if (endpoint.includes('/delta')) {
          const newDeltaEntities: Entity[] = response.data;
          setMission(prev => {
            if (!prev) return prev;
            // Build a map of existing entities to gracefully merge new ones
            const entityMap = new Map(prev.entities.map(e => [e.id, e]));
            newDeltaEntities.forEach(ne => entityMap.set(ne.id, ne));
            return { ...prev, entities: Array.from(entityMap.values()) };
          });
        } else {
          // Full Mission Data Payload
          setMission(response.data);
        }

        if (returnedETag) {
          updateETag(returnedETag.replace(/"/g, ''));
        }
      }
    } catch (err: any) {
      if (err.response && err.response.status === 304) {
        // Not modified, do nothing
      } else {
        console.error('Fetch error:', err);
      }
    }
  };

  // Polling Effect with Visibility Optimization
  useEffect(() => {
    if (!missionId) return;

    let intervalId: ReturnType<typeof setInterval> | null = null;

    const startPolling = () => {
      if (intervalId) return;
      // Immediately fetch upon returning to standard visibility
      handleFetchMission();
      intervalId = setInterval(() => {
        handleFetchMission();
      }, 1000);
    };

    const stopPolling = () => {
      if (intervalId) {
        clearInterval(intervalId);
        intervalId = null;
      }
    };

    const handleVisibilityChange = () => {
      if (document.hidden) {
        stopPolling();
      } else {
        startPolling();
      }
    };

    // Initial check
    if (!document.hidden) {
      startPolling();
    }

    document.addEventListener('visibilitychange', handleVisibilityChange);

    return () => {
      document.removeEventListener('visibilitychange', handleVisibilityChange);
      stopPolling();
    };
  }, [missionId]);

  // Click Map
  const handleMapClick = async (e: React.MouseEvent<HTMLDivElement>) => {
    if (!missionId || !eTagRef.current) return;

    const rect = e.currentTarget.getBoundingClientRect();
    const x = Math.round(e.clientX - rect.left);
    const y = Math.round(e.clientY - rect.top);

    const newEntity: Entity = {
      id: uuidv4(),
      x,
      y,
      type: 'dot',
    };

    // Optimistically update locally
    const originalMission = mission;
    const originalETag = eTagRef.current;

    const newMission = mission ? { ...mission, entities: [...mission.entities, newEntity] } : null;
    setMission(newMission);

    try {
      const response = await axios.post(
        `${API_BASE}/${missionId}/entities`,
        newEntity,
        {
          headers: {
            'If-Match': originalETag,
            'Content-Type': 'application/json'
          }
        }
      );

      // On success, update ETag to the new version returned by server
      const returnedETag = response.headers['etag'] || response.headers['Etag'] || response.headers['ETag'];
      if (returnedETag) {
        updateETag(returnedETag.replace(/"/g, ''));
      }
    } catch (err: any) {
      if (err.response && err.response.status === 412) {
        alert("Map updated by another user! Syncing...");
        // Revert optimistically updated state implicitly by fetching fresh state
        setMission(originalMission);
        updateETag(null); // force fetch to skip If-None-Match if needed
        await handleFetchMission(true);
      } else {
        console.error("Failed to add entity", err);
        setMission(originalMission);
      }
    }
  };

  return (
    <div className="container">
      <h1>Mission Planning System</h1>
      <div className="controls">
        <button onClick={handleCreateMission}>Create New Mission</button>
        <div className="join">
          <input
            type="text"
            placeholder="Mission ID to join"
            value={missionId}
            onChange={(e) => setMissionId(e.target.value)}
          />
          <button onClick={() => {
            updateETag(null);
            handleFetchMission(true);
          }}>Join Mission</button>
        </div>
      </div>

      {mission ? (
        <div className="workspace">
          <h2>Editing: {mission.name}</h2>
          <p className="subtitle">Current ETag: {currentETag ? new Date(parseInt(currentETag)).toLocaleString() : 'N/A'}</p>
          <div className="map-area" onClick={handleMapClick}>
            {mission.entities.map(ent => (
              <MemoizedEntity key={ent.id} entity={ent} />
            ))}
          </div>
        </div>
      ) : (
        <div className="empty-state">
          <p>Create or join a mission to start editing.</p>
        </div>
      )}
    </div>
  );
}

export default App;
