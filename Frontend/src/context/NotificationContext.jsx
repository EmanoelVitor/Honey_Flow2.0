import React, { createContext, useCallback, useContext, useEffect, useRef, useState } from 'react';
import { useLocation } from 'react-router-dom';
import { createNotificationSocket } from '../services/notificationService';
import ToastCenter from '../components/Toast';

const NotificationContext = createContext(null);

const MAX_HISTORY = 50;

const ToastItem = ({ toast, onRemove }) => {
    const handleClose = useCallback(() => onRemove(toast.id), [onRemove, toast.id]);
    return (
        <ToastCenter
            message={`${toast.title}: ${toast.message}`}
            type={toast.type}
            duration={5000}
            onClose={handleClose}
        />
    );
};

export const NotificationProvider = ({ children }) => {
    const location = useLocation();
    const [notifications, setNotifications] = useState([]);
    const [toasts, setToasts] = useState([]);
    const [status, setStatus] = useState('disconnected');
    const connectionRef = useRef(null);

    const handleIncoming = useCallback((n) => {
        const item = { ...n, read: false };
        setNotifications((prev) => [item, ...prev].slice(0, MAX_HISTORY));
        setToasts((prev) => [...prev, item]);
    }, []);

    // Login acontece sem recarregar a página: a cada troca de rota conferimos o token.
    // Com token e sem conexão -> conecta. Sem token (logout) -> fecha e limpa.
    useEffect(() => {
        const token = localStorage.getItem('Token');

        if (token && !connectionRef.current) {
            connectionRef.current = createNotificationSocket({
                getToken: () => localStorage.getItem('Token'),
                onMessage: handleIncoming,
                onStatus: setStatus,
            });
        }

        if (!token && connectionRef.current) {
            connectionRef.current.close();
            connectionRef.current = null;
            setNotifications([]);
            setToasts([]);
        }
    }, [location.pathname, handleIncoming]);

    // Fecha o socket ao desmontar o provider.
    useEffect(() => () => {
        connectionRef.current?.close();
        connectionRef.current = null;
    }, []);

    const removeToast = useCallback((id) => setToasts((prev) => prev.filter((t) => t.id !== id)), []);
    const markAllAsRead = useCallback(
        () => setNotifications((prev) => prev.map((n) => ({ ...n, read: true }))), []);
    const clearAll = useCallback(() => setNotifications([]), []);

    const unreadCount = notifications.filter((n) => !n.read).length;

    return (
        <NotificationContext.Provider
            value={{ notifications, unreadCount, status, markAllAsRead, clearAll }}
        >
            {children}
            <div className="toast-center-container">
                {toasts.map((t) => (
                    <ToastItem key={t.id} toast={t} onRemove={removeToast} />
                ))}
            </div>
        </NotificationContext.Provider>
    );
};

// eslint-disable-next-line react-refresh/only-export-components
export const useNotifications = () => {
    const ctx = useContext(NotificationContext);
    if (!ctx) throw new Error('useNotifications deve ser usado dentro de <NotificationProvider>');
    return ctx;
};
