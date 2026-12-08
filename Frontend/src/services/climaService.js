import { apiFetch } from './api';

// Clima Service: por padrão via API Gateway (rota /api/clima). VITE_CLIMA_API_URL acessa o serviço direto.
const CLIMA_API_URL =
    import.meta.env.VITE_CLIMA_API_URL || import.meta.env.VITE_API_URL || 'http://localhost:8080';

/**
 * Busca a previsão e a sugestão de período de colheita para uma coordenada.
 * @param {number} lat - Latitude (no backend: Coord_Y)
 * @param {number} lon - Longitude (no backend: Coord_X)
 */
export const buscarSugestaoColheita = (lat, lon) =>
    apiFetch(`/api/clima/colheita?lat=${lat}&lon=${lon}`, { baseUrl: CLIMA_API_URL });
