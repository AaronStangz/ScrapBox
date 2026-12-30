using UnityEngine;

public enum MaterialKind
{
    TrashBlock,
    WoodScrap
}

// Put this on the Trash Block prefab and the Wood Scrap prefab.
public class BuildMaterial : MonoBehaviour
{
    public MaterialKind kind;
}