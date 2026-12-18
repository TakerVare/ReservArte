<script setup lang="ts">
import { onMounted } from 'vue';
import { useRouter } from 'vue-router';
import { Text } from '@components/ui/text';
import { homeRouteFor } from '@features/auth/roles';
import { useAuthStore } from '@stores/authStore';

const router = useRouter();
const authStore = useAuthStore();

/**
 * Destino del reto OAuth: es la `returnUrl` que el backend recibe en el
 * challenge y la pantalla a la que redirige al volver del proveedor.
 *
 * Desde 1an3cktg5zk el callback de la API fija la cookie httpOnly del
 * refresh token ANTES de redirigir (D-17): la URL ya no lleva tokens, ni en
 * el éxito ni en los errores, y la sesión se recupera con refresh-token
 * desde el propio origen. Un fragmento con tokens (contrato anterior) ya no
 * abre sesión: se limpia de la barra de direcciones y se trata como fallo.
 */
onMounted(async () => {
  const params = new URLSearchParams(window.location.hash.replace(/^#/, ''));
  // El fragmento no sobrevive ni en la barra de direcciones ni en el
  // historial, sea el error del proveedor o tokens del contrato anterior.
  window.history.replaceState(null, '', window.location.pathname);

  if (params.get('error')) {
    // El código concreto del proveedor no se expone al usuario: LoginPage
    // traduce `oauth_failed` a un mensaje genérico. `replace` (y no `push`)
    // para que el botón Atrás no devuelva a este callback ya consumido.
    router.replace({ name: 'login', query: { error: 'oauth_failed' } });
    return;
  }

  await authStore.restoreSession();
  router.replace(
    authStore.isAuthenticated
      ? { name: homeRouteFor(authStore.user?.rol) } // inicio según rol (1an3cktg5zm)
      : { name: 'login', query: { error: 'oauth_failed' } }
  );
});
</script>

<template>
  <div class="flex min-h-screen items-center justify-center">
    <Text size="paragraph" class="text-muted-foreground" role="status">Iniciando sesión…</Text>
  </div>
</template>
