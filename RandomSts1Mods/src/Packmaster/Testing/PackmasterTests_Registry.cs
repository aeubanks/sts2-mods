namespace Packmaster.Testing;

internal static partial class PackmasterAutoTestRunner
{
    static partial void RegisterAdditionalPackTests(List<(string Name, Func<Task> Run)> tests)
    {
        RegisterWave1Tests(tests);
        RegisterWave2Tests(tests);
        RegisterWave3Tests(tests);
        RegisterWave4Tests(tests);
        RegisterWave5Tests(tests);
    }
}
