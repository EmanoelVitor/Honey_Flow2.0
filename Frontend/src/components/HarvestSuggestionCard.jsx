import React, { useEffect, useMemo, useState } from 'react';
import {
    Sun, CloudSun, Cloud, CloudFog, CloudDrizzle, CloudRain, CloudLightning, Snowflake,
    Droplets, Wind, CalendarCheck, AlertTriangle, RefreshCw
} from 'lucide-react';
import CustomSelect from './CustomSelect';
import { buscarApiarios } from '../services/apiarioService';
import { buscarSugestaoColheita } from '../services/climaService';
import '../assets/css/HarvestSuggestionCard.css';

// Código WMO (Open-Meteo) -> ícone
const iconForCode = (code) => {
    if (code === 0) return Sun;
    if (code <= 2) return CloudSun;
    if (code === 3) return Cloud;
    if (code === 45 || code === 48) return CloudFog;
    if (code >= 51 && code <= 57) return CloudDrizzle;
    if ((code >= 61 && code <= 67) || (code >= 80 && code <= 82)) return CloudRain;
    if ((code >= 71 && code <= 77) || code === 85 || code === 86) return Snowflake;
    if (code >= 95) return CloudLightning;
    return Cloud;
};

const scoreClass = (score) => {
    if (score >= 75) return 'score-otimo';
    if (score >= 55) return 'score-bom';
    if (score >= 35) return 'score-regular';
    return 'score-ruim';
};

const formatDia = (iso) => {
    const d = new Date(`${iso}T12:00:00`);
    const semana = d.toLocaleDateString('pt-BR', { weekday: 'short' }).replace('.', '');
    const data = d.toLocaleDateString('pt-BR', { day: '2-digit', month: '2-digit' });
    return { semana, data };
};

const parseCoords = (apiary) => {
    // No backend: Coord_Y = latitude, Coord_X = longitude (strings)
    const lat = parseFloat(apiary.coord_Y);
    const lon = parseFloat(apiary.coord_X);
    const valido = Number.isFinite(lat) && Number.isFinite(lon)
        && lat >= -90 && lat <= 90 && lon >= -180 && lon <= 180
        && !(lat === 0 && lon === 0);
    return valido ? { lat, lon } : null;
};

const HarvestSuggestionCard = () => {
    const [apiaries, setApiaries] = useState([]);
    const [selectedId, setSelectedId] = useState(null);
    const [loadingApiaries, setLoadingApiaries] = useState(true);

    const [data, setData] = useState(null);
    const [loading, setLoading] = useState(false);
    const [error, setError] = useState(null);
    const [selectedDay, setSelectedDay] = useState(null);
    const [reloadKey, setReloadKey] = useState(0);

    // 1) Carrega apiários ativos com coordenadas válidas
    useEffect(() => {
        let cancelled = false;
        (async () => {
            try {
                const res = await buscarApiarios();
                const lista = Array.isArray(res) ? res : (res?.dados ?? []);
                const validos = lista
                    .filter(a => a.atividade !== 0 && parseCoords(a))
                    .map(a => ({
                        id: String(a.id),
                        label: `Apiário ${a.id}${a.localizacao?.cidade ? ` — ${a.localizacao.cidade}` : ''}`,
                        ...parseCoords(a)
                    }));
                if (cancelled) return;
                setApiaries(validos);
                if (validos.length > 0) setSelectedId(validos[0].id);
            } catch (e) {
                if (!cancelled) setError(e.message || 'Erro ao carregar apiários.');
            } finally {
                if (!cancelled) setLoadingApiaries(false);
            }
        })();
        return () => { cancelled = true; };
    }, []);

    const selected = useMemo(
        () => apiaries.find(a => a.id === selectedId) ?? null,
        [apiaries, selectedId]
    );

    // 2) Consulta o Clima Service quando o apiário muda
    useEffect(() => {
        if (!selected) return;
        let cancelled = false;
        setLoading(true);
        setError(null);
        setSelectedDay(null);
        buscarSugestaoColheita(selected.lat, selected.lon)
            .then(res => { if (!cancelled) setData(res); })
            .catch(e => {
                if (!cancelled) {
                    setData(null);
                    setError(e.message || 'Não foi possível obter a previsão.');
                }
            })
            .finally(() => { if (!cancelled) setLoading(false); });
        return () => { cancelled = true; };
    }, [selected, reloadKey]);

    const janela = data?.melhorJanela;
    const diaDetalhe = data?.dias?.find(d => d.data === selectedDay);
    const isBestDay = (iso) => janela && iso >= janela.inicio && iso <= janela.fim;

    const AtualIcon = data ? iconForCode(data.atual.codigoTempo) : Cloud;

    return (
        <div className="harvest-card">
            <div className="harvest-header">
                <div className="harvest-title">
                    <CalendarCheck size={22} strokeWidth={1.5} />
                    <h3>Sugestão de colheita</h3>
                </div>
                <div className="harvest-controls">
                    {apiaries.length > 0 && (
                        <div className="harvest-select">
                            <CustomSelect
                                options={apiaries.map(a => ({ value: a.id, label: a.label }))}
                                value={selectedId}
                                onChange={setSelectedId}
                                placeholder="Selecione o apiário"
                            />
                        </div>
                    )}
                    <button
                        type="button"
                        className="harvest-refresh"
                        onClick={() => setReloadKey(k => k + 1)}
                        disabled={loading || !selected}
                        aria-label="Atualizar previsão"
                        title="Atualizar previsão"
                    >
                        <RefreshCw size={16} className={loading ? 'spin' : ''} />
                    </button>
                </div>
            </div>

            {loadingApiaries && <p className="harvest-muted">Carregando apiários…</p>}

            {!loadingApiaries && apiaries.length === 0 && !error && (
                <p className="harvest-muted">
                    Nenhum apiário com coordenadas cadastradas. Cadastre um apiário no mapa para ver a sugestão de colheita.
                </p>
            )}

            {error && (
                <div className="harvest-error" role="alert">
                    <AlertTriangle size={18} />
                    <span>{error}</span>
                </div>
            )}

            {loading && !data && <p className="harvest-muted">Consultando previsão do tempo…</p>}

            {data && (
                <>
                    <div className="harvest-now">
                        <AtualIcon size={40} strokeWidth={1.25} />
                        <div className="harvest-now-temp">{Math.round(data.atual.temperatura)}°C</div>
                        <div className="harvest-now-info">
                            <strong>{data.atual.condicao}</strong>
                            <span><Droplets size={14} /> {data.atual.umidade}%</span>
                            <span><Wind size={14} /> {Math.round(data.atual.ventoKmh)} km/h</span>
                        </div>
                    </div>

                    <div className={`harvest-recommendation ${janela ? 'is-good' : 'is-bad'}`}>
                        {janela ? <CalendarCheck size={20} /> : <AlertTriangle size={20} />}
                        <p>{data.recomendacao}</p>
                    </div>

                    <div className="harvest-days" role="list">
                        {data.dias.map(dia => {
                            const Icon = iconForCode(dia.codigoTempo);
                            const { semana, data: dataFmt } = formatDia(dia.data);
                            const ativo = selectedDay === dia.data;
                            return (
                                <button
                                    key={dia.data}
                                    type="button"
                                    role="listitem"
                                    className={`harvest-day ${scoreClass(dia.score)} ${isBestDay(dia.data) ? 'best' : ''} ${ativo ? 'active' : ''}`}
                                    onClick={() => setSelectedDay(ativo ? null : dia.data)}
                                    aria-pressed={ativo}
                                >
                                    <span className="day-name">{semana}</span>
                                    <span className="day-date">{dataFmt}</span>
                                    <Icon size={26} strokeWidth={1.5} />
                                    <span className="day-temp">
                                        {Math.round(dia.tempMax)}° <small>{Math.round(dia.tempMin)}°</small>
                                    </span>
                                    <span className="day-rain"><Droplets size={12} /> {dia.probabilidadeChuva}%</span>
                                    <span className="day-badge">{dia.classificacao}</span>
                                </button>
                            );
                        })}
                    </div>

                    {diaDetalhe && (
                        <div className="harvest-detail">
                            <strong>{diaDetalhe.condicao} — nota {diaDetalhe.score}/100</strong>
                            <ul>
                                {diaDetalhe.motivos.map(m => <li key={m}>{m}</li>)}
                            </ul>
                        </div>
                    )}

                    <p className="harvest-footnote">
                        Previsão via Open-Meteo para as coordenadas do apiário. Toque em um dia para ver os critérios.
                    </p>
                </>
            )}
        </div>
    );
};

export default HarvestSuggestionCard;
