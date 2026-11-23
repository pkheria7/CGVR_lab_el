using UnityEngine;
using VolcanoScope.Sim;

namespace VolcanoScope.Config
{
    [CreateAssetMenu(menuName = "VolcanoScope/Eruption Profile")]
    public class EruptionProfile : ScriptableObject
    {
        public IntensityLevel level = IntensityLevel.Medium;
        public EruptionParams parameters = EruptionParams.Medium();
    }
}
