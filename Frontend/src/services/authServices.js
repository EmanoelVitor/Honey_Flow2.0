import { apiFetch } from './api';

export const login = (email, password) =>
    apiFetch('/api/Auth/Login', {
        method: 'POST',
        body: JSON.stringify({ email, password }),
    });

export const register = (data) =>
    apiFetch('/api/Auth/Register', {
        method: 'POST',
        body: JSON.stringify(data),
    });

export const forgotPassword = (email) =>
    apiFetch('/api/Auth/forgot-password', {
        method: 'POST',
        body: JSON.stringify({ email }),
    });

export const resetPassword = (token, newPassword) =>
    apiFetch('/api/Auth/reset-password', {
        method: 'POST',
        body: JSON.stringify({ token, newPassword }),
    });
