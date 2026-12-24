/// <summary>
/// Open/Closed contract for any UI visual component that reacts to indexed style/theme states
/// (e.g., 0 = Default/Light, 1 = Alternate/Dark or Selected).
/// </summary>
public interface IThemeStyleable
{
    void ApplyTheme(int styleIndex, float duration);
}
