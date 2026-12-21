using Game.Settings;
using MedianGrassReplacement.Systems;
namespace MedianGrassReplacement
{
    public sealed partial class Setting
    {
        private string _defaultParkingBayStyle = DefaultParkingBayPolicy.None;

        // Applied to roads the player builds from now on; existing roads keep what they have.
        [SettingsUIDropdown(typeof(Setting), nameof(GetDefaultParkingBayChoices))]
        [SettingsUISection(kMainTab, kParkingGroup)]
        public string DefaultParkingBayStyle
        {
            get => _defaultParkingBayStyle;
            set
            {
                string next = DefaultParkingBayPolicy.Normalize(value);
                if (next == _defaultParkingBayStyle) return;
                _defaultParkingBayStyle = next;
                if (_runtimeEventsEnabled) ApplyAndSave();
            }
        }

        public Game.UI.Widgets.DropdownItem<string>[] GetDefaultParkingBayChoices()
        {
            var items = new Game.UI.Widgets.DropdownItem<string>[DefaultParkingBayPolicy.Names.Length];
            for (int i = 0; i < items.Length; i++)
                items[i] = new Game.UI.Widgets.DropdownItem<string> { value = DefaultParkingBayPolicy.Names[i], displayName = Localization.LocalizationService.Localized(DefaultParkingBayPolicy.Label(DefaultParkingBayPolicy.Names[i])) };
            return items;
        }
    }
}
