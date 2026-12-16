import { describe, expect, it } from 'vitest';
import { metaCredentialsSchema } from '../meta-credentials.schema';

describe('metaCredentialsSchema', () => {
  it('admite identificador y token', () => {
    expect(
      metaCredentialsSchema.parse({ metaPhoneNumberId: ' 123 ', metaAccessToken: 'tok' })
    ).toEqual({ metaPhoneNumberId: '123', metaAccessToken: 'tok' });
  });

  it('admite el token vacío o ausente', () => {
    expect(metaCredentialsSchema.parse({ metaPhoneNumberId: '123' }).metaAccessToken).toBe('');
    expect(
      metaCredentialsSchema.parse({ metaPhoneNumberId: '123', metaAccessToken: '' }).metaAccessToken
    ).toBe('');
  });

  it('rechaza el identificador vacío o en blanco', () => {
    for (const id of ['', '   ']) {
      const result = metaCredentialsSchema.safeParse({ metaPhoneNumberId: id });
      expect(result.success).toBe(false);
      if (!result.success) expect(result.error.issues[0].path[0]).toBe('metaPhoneNumberId');
    }
  });
});
