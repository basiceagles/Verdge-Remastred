using UnityEngine;

public class Surface : MonoBehaviour
{
    [SerializeField] private GroundMaterialData groundData;

    public GroundMaterialData GroundData => groundData;
}
