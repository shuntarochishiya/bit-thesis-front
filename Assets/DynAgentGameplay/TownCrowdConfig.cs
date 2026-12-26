using UnityEngine;

namespace DynAgentGameplay
{
    // References to existing prefabs; models are not copied or modified.
    public sealed class TownCrowdConfig : ScriptableObject
    {
        public GameObject[] prefabs;
        [Range(0, 30)] public int population = 12;
    }
}
