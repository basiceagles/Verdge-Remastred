using SmallHedge.SoundManager;
using UnityEngine;

[CreateAssetMenu(menuName = "Small Hedge/Ground Material Data")]
public class GroundMaterialData : ScriptableObject
{
    [Header("Footsteps")]
    public SoundType footstepSound = SoundType.FOOTSTEPCONCRETE;

    [Header("Fall")]
    public SoundType fallSound = SoundType.FALL;
}
