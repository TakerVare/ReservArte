import { afterEach, describe, expect, it } from 'vitest';
import apiClient from '@lib/api/client';
import { getReminderConfigurations, updateReminderConfiguration } from '../reminders.api';
import { ApiRequestError } from '@lib/api/request';

const originalAdapter = apiClient.defaults.adapter;

afterEach(() => {
  apiClient.defaults.adapter = originalAdapter;
});

describe('reminders API', () => {
  const mockConfig = {
    id: 1,
    reminderOrder: 1,
    hoursBeforeAppointment: 24,
    channel: 'email',
    isActive: true,
    allowedSendStartTime: '09:00',
    allowedSendEndTime: '20:30',
    messageTemplateId: 1,
    messageTemplateName: 'Recordatorio 24h',
  };

  it('getReminderConfigurations returns the items array', async () => {
    const seen: { method?: string; url?: string }[] = [];
    apiClient.defaults.adapter = async (config) => {
      seen.push({ method: config.method, url: config.url });
      return {
        status: 200,
        statusText: '',
        headers: {},
        config,
        data: { success: true, data: { items: [mockConfig] }, error: null, meta: {} },
      };
    };

    const result = await getReminderConfigurations();

    expect(result).toEqual([mockConfig]);
    expect(seen[0]).toEqual({ method: 'get', url: '/api/v1/reminders/configuration' });
  });

  it('updateReminderConfiguration makes PUT to the correct URL with the received body', async () => {
    const input = {
      hoursBeforeAppointment: 48,
      channel: 'whatsapp' as const,
      isActive: true,
      allowedSendStartTime: '10:00',
      allowedSendEndTime: '18:00',
    };

    const seen: { method?: string; url?: string; data?: unknown }[] = [];
    apiClient.defaults.adapter = async (config) => {
      seen.push({ method: config.method, url: config.url, data: config.data });
      return {
        status: 200,
        statusText: '',
        headers: {},
        config,
        data: { success: true, data: mockConfig, error: null, meta: {} },
      };
    };

    const result = await updateReminderConfiguration(1, input);

    expect(result).toEqual(mockConfig);
    expect(seen[0]!.method).toBe('put');
    expect(seen[0]!.url).toBe('/api/v1/reminders/configuration/1');
    expect(seen[0]!.data).toBeDefined();
  });

  it('updateReminderConfiguration rejects with ApiRequestError on 400', async () => {
    const errorResponse = {
      success: false,
      data: null,
      error: {
        code: 'GEN_VALIDATION_FAILED',
        message: 'Validation failed',
        details: [],
      },
      meta: {},
    };

    apiClient.defaults.adapter = async (config) => {
      return {
        status: 400,
        statusText: '',
        headers: {},
        config,
        data: errorResponse,
      };
    };

    await expect(
      updateReminderConfiguration(1, {
        hoursBeforeAppointment: 24,
        channel: 'email',
        isActive: true,
        allowedSendStartTime: null,
        allowedSendEndTime: null,
      })
    ).rejects.toThrow(ApiRequestError);

    await expect(
      updateReminderConfiguration(1, {
        hoursBeforeAppointment: 24,
        channel: 'email',
        isActive: true,
        allowedSendStartTime: null,
        allowedSendEndTime: null,
      })
    ).rejects.toMatchObject({
      code: 'GEN_VALIDATION_FAILED',
    });
  });
});
