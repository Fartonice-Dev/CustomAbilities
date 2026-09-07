namespace CustomAbilities.Models;

public class AbilityPreset
{
    public string Name { get; set; }
    public Dictionary<int, int[]> AbilitySlotDefinitions { get; set; }
    public int[] BaselineAbilities { get; set; }
}
