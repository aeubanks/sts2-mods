namespace Packmaster.Testing;

internal static partial class PackmasterAutoTestRunner
{
    static partial void RegisterAdditionalPackTests(List<(string Name, Func<Task> Run)> tests)
    {
        RegisterBasicsAndUtilityTests(tests);
        RegisterMechanicsPackTests(tests);
        RegisterOrbAndWeaponPackTests(tests);
        RegisterSpecialtyPackTests(tests);
        RegisterClassicAndRegressionTests(tests);
    }
}
