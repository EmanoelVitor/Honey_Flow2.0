import { apiFetch } from './api';

// URL do Clima Service (microsserviço independente do BackendApi)
const CLIMA_API_URL = import.meta.env.VITE_CLIMA_API_URL || 'http://localhost:8084';

/**
 * Busca a previsão e a sugestão de período de colheita para uma coordenada.
 * @param {number} lat - Latitude (no backend: Coord_Y)
 * @param {number} lon - Longitude (no backend: Coord_X)
 */
export const buscarSugestaoColheita = (lat, lon) =>
    apiFetch(`/api/clima/colheita?lat=${lat}&lon=${lon}`, { baseUrl: CLIMA_API_URL });
