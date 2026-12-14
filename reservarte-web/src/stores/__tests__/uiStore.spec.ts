import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { createPinia, setActivePinia } from 'pinia';
import { useUiStore } from '../uiStore';

describe('uiStore', () => {
  beforeEach(() => {
    setActivePinia(createPinia());
  });

  afterEach(() => {
    // El store se reinicia automáticamente con createPinia()
  });

  it('estado inicial sin carga ni avisos', () => {
    const store = useUiStore();

    expect(store.isLoading).toBe(false);
    expect(store.toasts).toEqual([]);
  });

  it('addToast usa info por defecto', () => {
    const store = useUiStore();

    store.addToast('Test message');

    expect(store.toasts).toHaveLength(1);
    expect(store.toasts[0]).toEqual({
      id: expect.any(Number),
      message: 'Test message',
      type: 'info',
    });
  });

  it('addToast respeta el tipo', () => {
    const store = useUiStore();

    store.addToast('Error message', 'error');

    expect(store.toasts).toHaveLength(1);
    expect(store.toasts[0]).toEqual({
      id: expect.any(Number),
      message: 'Error message',
      type: 'error',
    });
  });

  it('removeToast quita solo el aviso indicado', () => {
    const store = useUiStore();

    // Añadir dos avisos
    store.addToast('First toast', 'info');
    store.addToast('Second toast', 'warning');

    expect(store.toasts).toHaveLength(2);

    // Quitar el primero (id más bajo)
    const firstToastId = store.toasts[0].id;
    store.removeToast(firstToastId);

    expect(store.toasts).toHaveLength(1);
    expect(store.toasts[0].message).toBe('Second toast');
    expect(store.toasts[0].type).toBe('warning');
  });
});
