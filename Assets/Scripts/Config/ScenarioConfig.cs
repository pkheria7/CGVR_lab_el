using UnityEngine;
using VolcanoScope.Sim;

namespace VolcanoScope.Config
{
    [CreateAssetMenu(menuName = "VolcanoScope/Scenario Config")]
    public class ScenarioConfig : ScriptableObject
    {
        public ScenarioParams parameters = ScenarioParams.S1();
    }
}
