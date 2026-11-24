using UnityEngine;

public class Surface : MonoBehaviour
{
    [SerializeField] private GroundMaterialData groundData;

    public GroundMaterialData GroundData => groundData;

    public void SetGroundData(GroundMaterialData data)
    {
        groundData = data;
    }
}
