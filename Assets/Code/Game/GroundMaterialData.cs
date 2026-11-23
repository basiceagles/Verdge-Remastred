using SmallHedge.SoundManager;
using UnityEngine;

[CreateAssetMenu(menuName = "Small Hedge/Ground Material Data")]
public class GroundMaterialData : ScriptableObject
{
    [Header("Footsteps")]
    public SoundType footstepSound = SoundType.FOOTSTEPCONCRETE;

    [Header("Fall")]
    public SoundType fallSound = SoundType.FALL;

    [Header("Landing")]
    [Tooltip("Unique land sound played when touching this surface. " +
             "Defaults to the Fall sound when left as FALL.")]
    public SoundType landSound = SoundType.FALL;
}
