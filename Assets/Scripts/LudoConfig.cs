using FourSquare.Core;
using UnityEngine;

// Game settings you can change in the Inspector: points for each scoring event and the AI's weights.
// The game loads the asset at Assets/Resources/LudoConfig.asset; without it the defaults are used.
[CreateAssetMenu(menuName = "The 4 Square/Game Config", fileName = "LudoConfig")]
public sealed class LudoConfig : ScriptableObject
{
    public ScoreTable Scores = new();
    public AiWeights Ai = new();

    public static LudoConfig Load()
    {
        var config = Resources.Load<LudoConfig>("LudoConfig");
        return config != null ? config : CreateInstance<LudoConfig>();
    }
}
