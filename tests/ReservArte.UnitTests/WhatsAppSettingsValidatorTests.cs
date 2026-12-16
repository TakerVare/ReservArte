using AwesomeAssertions;
using ReservArte.Application.DTOs.Organizations;
using ReservArte.Application.Validators.Organizations;
using ReservArte.Domain.Entities;
using Xunit;

namespace ReservArte.UnitTests;

/// <summary>Validación de la configuración de WhatsApp del centro (H-51).</summary>
public class WhatsAppSettingsValidatorTests
{
    private static readonly UpdateWhatsAppSettingsRequestValidator Validator = new();

    [Fact]
    public void Un_proveedor_fuera_del_catalogo_se_rechaza()
    {
        var request = new UpdateWhatsAppSettingsRequest(
            Provider: "twilio",
            WahaSession: null,
            MetaPhoneNumberId: null,
            MetaAccessToken: null,
            AcceptWahaRisk: false);

        Validator.Validate(request).Errors.Should().ContainSingle()
            .Which.PropertyName.Should().Be(nameof(UpdateWhatsAppSettingsRequest.Provider));
    }

    [Fact]
    public void Con_WAHA_la_sesion_es_obligatoria()
    {
        var request = new UpdateWhatsAppSettingsRequest(
            Provider: WhatsAppProviders.Waha,
            WahaSession: null,
            MetaPhoneNumberId: null,
            MetaAccessToken: null,
            AcceptWahaRisk: true);

        Validator.Validate(request).Errors.Should().ContainSingle()
            .Which.PropertyName.Should().Be(nameof(UpdateWhatsAppSettingsRequest.WahaSession));
    }

    [Fact]
    public void Con_WAHA_hay_que_aceptar_el_riesgo()
    {
        var request = new UpdateWhatsAppSettingsRequest(
            Provider: WhatsAppProviders.Waha,
            WahaSession: "session-abc",
            MetaPhoneNumberId: null,
            MetaAccessToken: null,
            AcceptWahaRisk: false);

        Validator.Validate(request).Errors.Should().ContainSingle()
            .Which.PropertyName.Should().Be(nameof(UpdateWhatsAppSettingsRequest.AcceptWahaRisk));
    }

    [Fact]
    public void Con_Meta_el_numero_es_obligatorio_y_solo_digitos()
    {
        var request = new UpdateWhatsAppSettingsRequest(
            Provider: WhatsAppProviders.Meta,
            WahaSession: null,
            MetaPhoneNumberId: "abc-123",
            MetaAccessToken: "token-x",
            AcceptWahaRisk: false);

        Validator.Validate(request).Errors.Should().ContainSingle()
            .Which.PropertyName.Should().Be(nameof(UpdateWhatsAppSettingsRequest.MetaPhoneNumberId));
    }

    [Fact]
    public void Sin_proveedor_no_se_exige_nada_mas()
    {
        var request = new UpdateWhatsAppSettingsRequest(
            Provider: WhatsAppProviders.None,
            WahaSession: null,
            MetaPhoneNumberId: null,
            MetaAccessToken: null,
            AcceptWahaRisk: false);

        Validator.Validate(request).IsValid.Should().BeTrue();
    }
}
