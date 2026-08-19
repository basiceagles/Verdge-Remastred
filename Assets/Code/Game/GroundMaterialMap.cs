using UnityEngine;

[CreateAssetMenu(menuName = "Small Hedge/Ground Material Map")]
public class GroundMaterialMap : ScriptableObject
{
    public GroundMaterialEntry[] entries;

    public GroundMaterialData GetGroundData(PhysicsMaterial physicMat)
    {
        if (physicMat == null || entries == null) return null;

        for (int i = 0; i < entries.Length; i++)
        {
            if (entries[i].physicMaterial == physicMat)
                return entries[i].groundData;
        }

        return null;
    }

    public GroundMaterialData GetGroundData(GameObject groundObject)
    {
        if (groundObject == null) return null;

        PhysicsMaterial physicMat = groundObject.GetComponent<Collider>()?.sharedMaterial;
        return GetGroundData(physicMat);
    }
}

[System.Serializable]
public class GroundMaterialEntry
{
    public string name;
    public PhysicsMaterial physicMaterial;
    public GroundMaterialData groundData;
}
