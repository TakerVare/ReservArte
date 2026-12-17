import { createApp } from 'vue';
import { createPinia } from 'pinia';
import App from './App.vue';
import { router } from '@/router';
import { i18n } from '@/i18n';
import { setSessionRefresher } from '@lib/api/accessToken';
import { useAuthStore } from '@stores/authStore';
import '@/styles/globals.css';

// Pinia en una constante: el interceptor de `client.ts` renueva el access
// token al recibir un 401 llamando al refresher registrado aquí, SIN importar
// el store (importarlo crearía el ciclo client → store → auth.api → client).
const pinia = createPinia();
setSessionRefresher(() => useAuthStore(pinia).refreshAccessToken());

createApp(App).use(pinia).use(router).use(i18n).mount('#app');
