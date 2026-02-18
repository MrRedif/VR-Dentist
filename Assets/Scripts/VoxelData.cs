using System;
using UnityEngine;

[Serializable]
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
public struct VoxelData
{
    public float distance;
    public int materialID;// 0=Air, 1=Enamel, 2=Dentin, 3=Pulp
}