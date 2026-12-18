import { describe, expect, it } from 'vitest';
import { metaCredentialsSchema } from '../meta-credentials.schema';

const fieldsWithError = (tokenConfigured: boolean, input: object) => {
  const result = metaCredentialsSchema(tokenConfigured).safeParse(input);
  return result.success ? [] : result.error.issues.map((issue) => issue.path[0]);
};

describe('metaCredentialsSchema', () => {
  it('acepta identificador de dígitos y token', () => {
    expect(
      fieldsWithError(false, { metaPhoneNumberId: '1234567890', metaAccessToken: 'tk' })
    ).toEqual([]);
  });

  it('exige el identificador', () => {
    expect(fieldsWithError(true, { metaPhoneNumberId: '', metaAccessToken: '' })).toEqual([
      'metaPhoneNumberId',
    ]);
  });

  it('rechaza un identificador con algo que no son dígitos', () => {
    for (const id of ['abc-123', '12 34', '12a']) {
      expect(fieldsWithError(true, { metaPhoneNumberId: id, metaAccessToken: '' })).toEqual([
        'metaPhoneNumberId',
      ]);
    }
  });

  it('exige el token si no hay uno guardado', () => {
    expect(fieldsWithError(false, { metaPhoneNumberId: '123', metaAccessToken: '' })).toEqual([
      'metaAccessToken',
    ]);
  });

  it('con token guardado, vacío lo conserva', () => {
    expect(fieldsWithError(true, { metaPhoneNumberId: '123', metaAccessToken: '' })).toEqual([]);
  });
});
