/**
 * Cliente WebSocket do Notification Service.
 *
 * O frontend nunca fala direto com o serviço: a conexão passa pelo API Gateway
 * (rota /ws/notifications), o mesmo endereço base usado pelas chamadas REST.
 *
 * URL final:  ws(s)://<gateway>/ws/notifications?access_token=<JWT>
 * (o navegador não permite header Authorization em WebSocket, por isso a query string)
 */

const getHttpBase = () => import.meta.env.VITE_API_URL || 'http://localhost:8080';

export const getNotificationsWsUrl = (token) => {
    const base = import.meta.env.VITE_WS_URL || getHttpBase().replace(/^http/i, 'ws');
    return `${base.replace(/\/$/, '')}/ws/notifications?access_token=${encodeURIComponent(token)}`;
};

const MAX_DELAY_MS = 30000;

/**
 * Abre a conexão e reconecta sozinho (backoff exponencial) se cair.
 * @param {{ getToken: () => string|null, onMessage: (n: object) => void, onStatus?: (s: string) => void }} opts
 */
export const createNotificationSocket = ({ getToken, onMessage, onStatus = () => {} }) => {
    let socket = null;
    let retryTimer = null;
    let attempts = 0;
    let closedByUser = false;

    const connect = () => {
        const token = getToken();
        if (!token || closedByUser) return;

        onStatus('connecting');
        socket = new WebSocket(getNotificationsWsUrl(token));

        socket.onopen = () => {
            attempts = 0;
            onStatus('connected');
            console.log('%c[Notifications] WebSocket conectado', 'color: #10b981; font-weight: bold;');
        };

        socket.onmessage = (event) => {
            try {
                onMessage(JSON.parse(event.data));
            } catch (err) {
                console.error('[Notifications] Mensagem inválida:', event.data, err);
            }
        };

        socket.onclose = () => {
            socket = null;
            if (closedByUser) return onStatus('disconnected');

            onStatus('reconnecting');
            const delay = Math.min(1000 * 2 ** attempts, MAX_DELAY_MS);
            attempts += 1;
            retryTimer = setTimeout(connect, delay);
        };

        socket.onerror = () => socket?.close();
    };

    const close = () => {
        closedByUser = true;
        clearTimeout(retryTimer);
        socket?.close();
        socket = null;
    };

    connect();
    return { close };
};
