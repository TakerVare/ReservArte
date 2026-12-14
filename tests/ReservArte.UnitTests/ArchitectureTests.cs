using System.Reflection;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc;
using ReservArte.API.Controllers;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Persistence;
using ReservArte.Shared.Api;
using Xunit;

namespace ReservArte.UnitTests;

/// <summary>
/// Invariantes de arquitectura comprobadas por reflexión, sin dependencias nuevas (fábrica local
/// F1c, RA-1an3cktfy37). Cada mensaje dice cómo arreglarlo: quien lo lee puede ser un modelo.
/// </summary>
public class ArchitectureTests
{
    private static readonly Assembly Domain = typeof(Appointment).Assembly;
    private static readonly Assembly Shared = typeof(ErrorCodes).Assembly;
    private static readonly Assembly Application = typeof(IReminderService).Assembly;
    private static readonly Assembly Infrastructure = typeof(AppDbContext).Assembly;
    private static readonly Assembly Api = typeof(ApiControllerBase).Assembly;

    /// <summary>Dominios de los códigos de error (vol. 1 §5.1.2). Uno nuevo se añade aquí.</summary>
    private static readonly string[] ErrorPrefixes = ["GEN", "AUTH", "ORG", "APT", "CUST", "EMP", "SVC", "PAY", "REM"];

    /// <summary>Controladores sin envelope por diseño: el health check (vol. 1 §5.1.1).</summary>
    private static readonly Type[] ControllersWithoutEnvelope = [typeof(HealthController)];

    [Theory]
    [InlineData("ReservArte.Domain", new string[0])]
    [InlineData("ReservArte.Shared", new string[0])]
    [InlineData("ReservArte.Application", new[] { "ReservArte.Domain", "ReservArte.Shared" })]
    [InlineData("ReservArte.Infrastructure", new[] { "ReservArte.Domain", "ReservArte.Application", "ReservArte.Shared" })]
    public void Cada_capa_solo_depende_de_las_capas_permitidas(string layer, string[] allowed)
    {
        var assembly = new[] { Domain, Shared, Application, Infrastructure }.Single(a => a.GetName().Name == layer);

        var forbidden = assembly.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(name => name.StartsWith("ReservArte.", StringComparison.Ordinal) && !allowed.Contains(name))
            .ToList();

        // Las referencias del .csproj también cuentan: una constante se copia en línea al compilar y
        // no deja rastro en el ensamblado, pero la dependencia entre proyectos existe igual.
        forbidden.AddRange(DeclaredProjectReferences(layer).Where(name => !allowed.Contains(name)));

        forbidden.Distinct().Should().BeEmpty(
            (allowed.Length == 0
                ? $"{layer} no puede depender de ningún otro proyecto. "
                : $"{layer} solo puede depender de {string.Join(", ", allowed)}. ") +
            "Quita la ProjectReference y mueve el tipo a la capa correcta, o define una interfaz en Application " +
            "(o Domain) e impleméntala en Infrastructure");
    }

    [Fact]
    public void Los_codigos_de_error_tienen_prefijo_de_dominio_y_formato_MAYUSCULAS_SNAKE_CASE()
    {
        var format = new Regex($"^({string.Join('|', ErrorPrefixes)})(_[A-Z0-9]+)+$");

        var wrong = ErrorCodeFields()
            .Select(f => (string)f.GetRawConstantValue()!)
            .Where(code => !format.IsMatch(code))
            .ToList();

        wrong.Should().BeEmpty(
            $"cada código de ErrorCodes es PREFIJO_EN_MAYUSCULAS con un prefijo de dominio ({string.Join(", ", ErrorPrefixes)}). " +
            "Corrige el valor, o, si es un dominio nuevo, añade su prefijo a ErrorPrefixes en este test y al vol. 1 §5.1.2");
    }

    [Fact]
    public void Los_codigos_de_error_son_unicos_y_el_nombre_de_la_constante_coincide_con_el_valor()
    {
        var fields = ErrorCodeFields().ToList();

        var duplicates = fields
            .GroupBy(f => (string)f.GetRawConstantValue()!)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();
        duplicates.Should().BeEmpty("dos constantes de ErrorCodes no pueden tener el mismo código: reutiliza la que ya existe");

        var mismatched = fields
            .Where(f => f.Name != ToPascalCase((string)f.GetRawConstantValue()!))
            .Select(f => $"{f.Name} = \"{f.GetRawConstantValue()}\" (se esperaba {ToPascalCase((string)f.GetRawConstantValue()!)})")
            .ToList();
        mismatched.Should().BeEmpty("el nombre de la constante es el código en PascalCase (GEN_NOT_FOUND → GenNotFound): renombra la constante");
    }

    [Fact]
    public void Los_controladores_heredan_de_ApiControllerBase()
    {
        var wrong = Controllers()
            .Where(t => !t.IsSubclassOf(typeof(ApiControllerBase)) && !ControllersWithoutEnvelope.Contains(t))
            .Select(t => t.Name)
            .ToList();

        wrong.Should().BeEmpty(
            "todo controlador hereda de ApiControllerBase, que da el envelope, la validación y el meta. " +
            "Cambia «: ControllerBase» por «: ApiControllerBase»");
    }

    [Fact]
    public void Las_acciones_devuelven_IActionResult_para_responder_siempre_con_envelope()
    {
        var wrong = Controllers()
            .Where(t => !ControllersWithoutEnvelope.Contains(t))
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => !m.IsSpecialName && m.GetCustomAttribute<NonActionAttribute>() is null)
                .Where(m => m.ReturnType != typeof(IActionResult) && m.ReturnType != typeof(Task<IActionResult>))
                .Select(m => $"{t.Name}.{m.Name} devuelve {m.ReturnType.Name}"))
            .ToList();

        wrong.Should().BeEmpty(
            "una acción que devuelve un tipo concreto o ActionResult<T> se salta el envelope { success, data, error, meta }. " +
            "Devuelve Task<IActionResult> con Ok(ApiResponse.Ok(datos, Meta)) o Failure(...)/FromFailure(...)");
    }

    /// <summary>Nombres de ensamblado de las ProjectReference del .csproj de una capa.</summary>
    private static IEnumerable<string> DeclaredProjectReferences(string layer)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "ReservArte.sln")))
        {
            root = root.Parent;
        }

        root.Should().NotBeNull("los tests de arquitectura se ejecutan dentro del repositorio");
        var csproj = Directory.GetFiles(root!.FullName, $"{layer}.csproj", SearchOption.AllDirectories)
            .Single(path => !path.Contains($"{Path.DirectorySeparatorChar}tests{Path.DirectorySeparatorChar}"));

        return Regex.Matches(File.ReadAllText(csproj), @"<ProjectReference\s+Include=""[^""]*?([^""\\/]+)\.csproj""")
            .Select(m => m.Groups[1].Value);
    }

    private static IEnumerable<FieldInfo> ErrorCodeFields() =>
        typeof(ErrorCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string));

    private static IEnumerable<Type> Controllers() =>
        Api.GetTypes().Where(t => t.IsClass && !t.IsAbstract && t.IsSubclassOf(typeof(ControllerBase)));

    private static string ToPascalCase(string code) =>
        string.Concat(code.Split('_').Select(part => part[..1] + part[1..].ToLowerInvariant()));
}
