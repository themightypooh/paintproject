using Sandbox;

[GameResource( "Unit Data", "unit", "Defines a paintable unit for the game.", Icon = "brush" )]
public partial class UnitData : GameResource
{
    [Property] public string UnitName { get; set; } = "New Unit";
    [Property] public PrefabFile Prefab { get; set; }
}
