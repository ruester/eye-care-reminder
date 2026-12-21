using Xunit;

namespace EyeCareReminder.Tests
{
    /// <summary>Test classes that point the static <see cref="Settings.KeyPath"/> to a throwaway key never run in parallel.</summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class SettingsKeyCollection
    {
        public const string Name = "Settings key";
    }
}
