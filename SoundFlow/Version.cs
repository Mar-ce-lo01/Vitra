using System.Reflection;

[assembly: AssemblyProduct("Vitra")]
[assembly: AssemblyVersion(VitraVersion.Number + ".0")]
[assembly: AssemblyFileVersion(VitraVersion.Number + ".0")]
[assembly: AssemblyInformationalVersion(VitraVersion.Number)]

internal static class VitraVersion
{
    internal const string Number = "3.0.0";
    internal const string UserAgent = "Vitra/" + Number;
}
