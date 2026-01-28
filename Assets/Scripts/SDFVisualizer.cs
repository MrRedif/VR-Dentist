using UnityEngine;

namespace MarchingCubes
{

    [RequireComponent(typeof(MeshFilter))]
    [RequireComponent(typeof(MeshRenderer))]
    sealed class SDFVisualizer : MonoBehaviour
    {
        [SerializeField] Texture3D volumeTexture;
        const float GRID_SCALE = 0.016f;
        [SerializeField] int _triangleBudget = 500000;
        [SerializeField] float surfaceValue = 0f;

        [SerializeField] ComputeShader builderCompute = null;

        ComputeBuffer voxelBuffer;
        MeshBuilder builder;
        Vector3Int dims;

        [Header("Carving Settings")]
        [SerializeField] ComputeShader _carverCompute;
        [SerializeField] float _drillRadius = 0.05f;
        [SerializeField] float _drillStrength = 1.0f;

        [SerializeField] Transform _drillTipVisual;
        [SerializeField] float _moveSpeed = 0.5f;

        MeshFilter meshFilter;

        private void Awake()
        {
            meshFilter = GetComponent<MeshFilter>();
        }

        void Start()
        {
            if (volumeTexture == null)
            {
                Debug.LogError("Please assign the 3D Texture (SDF) from the VFX Bake Tool!");
                return;
            }

            dims = new Vector3Int(volumeTexture.width, volumeTexture.height, volumeTexture.depth);
            int voxelCount = dims.x * dims.y * dims.z;

            voxelBuffer = new ComputeBuffer(voxelCount, sizeof(float));

            Color[] pixels = volumeTexture.GetPixels();
            float[] voxels = new float[pixels.Length];

            for (int z = 0; z < dims.z; z++)
            {
                for (int y = 0; y < dims.y; y++)
                {
                    for (int x = 0; x < dims.x; x++)
                    {
                        // Keijiro's indexing: x + (y * W) + (z * W * H)
                        int index = x + (y * dims.x) + (z * dims.x * dims.y);

                        float rawDistance = pixels[index].r;
                        voxels[index] = -rawDistance;
                    }
                }
            }

            voxelBuffer.SetData(voxels);
            builder = new MeshBuilder(dims, _triangleBudget, builderCompute);
            Debug.Log($"SDF Initialized: {dims.x}x{dims.y}x{dims.z}. Total Voxels: {voxelCount}");
        }

        void Update()
        {
            if (voxelBuffer == null) return;

            float moveX = Input.GetAxis("Horizontal");
            float moveY = Input.GetAxis("Vertical");
            float moveZ = 0;
            if (Input.GetKey(KeyCode.Q)) moveZ = 1;
            if (Input.GetKey(KeyCode.E)) moveZ = -1;

            Vector3 moveDir = new Vector3(moveX, moveY, moveZ);
            _drillTipVisual.position += moveDir * _moveSpeed * Time.deltaTime;

            Vector3 drillPos01 = CalculateDrillPos();

            int carveKern = _carverCompute.FindKernel("Carve");
            _carverCompute.SetBuffer(carveKern, "Voxels", voxelBuffer);
            _carverCompute.SetInts("Dims", dims.x, dims.y, dims.z);
            _carverCompute.SetVector("DrillPos", drillPos01);
            _carverCompute.SetFloat("DrillRadius", _drillRadius);
            _carverCompute.SetFloat("DrillStrength", _drillStrength * Time.deltaTime);
            _carverCompute.Dispatch(carveKern, Mathf.CeilToInt(dims.x / 8f), Mathf.CeilToInt(dims.y / 8f), Mathf.CeilToInt(dims.z / 8f));

            //Build the Visual Mesh
            builder.BuildIsosurface(voxelBuffer, surfaceValue, GRID_SCALE);
            meshFilter.sharedMesh = builder.Mesh;
        }

        private Vector3 CalculateDrillPos()
        {
            //Calculate the total size of voxel grid in world units
            Vector3 gridSizeWorld = new Vector3(dims.x, dims.y, dims.z) * GRID_SCALE;

            Vector3 localPos = transform.InverseTransformPoint(_drillTipVisual.position);

            // Shift the local position by half the grid size
            // This aligns the (0,0,0) corner of the voxels with the "bottom-back-left" 
            // of your object, making the pivot the center of the tooth.
            Vector3 centeredLocalPos = localPos + (gridSizeWorld * 0.5f);

            // 4. Map to 0-1 Voxel Space
            Vector3 drillPos01 = new Vector3(
                centeredLocalPos.x / gridSizeWorld.x,
                centeredLocalPos.y / gridSizeWorld.y,
                centeredLocalPos.z / gridSizeWorld.z
            );

            drillPos01.x = Mathf.Clamp01(drillPos01.x);
            drillPos01.y = Mathf.Clamp01(drillPos01.y);
            drillPos01.z = Mathf.Clamp01(drillPos01.z);
            return drillPos01;
        }

        void OnDestroy()
        {
            voxelBuffer?.Dispose();
            builder?.Dispose();
        }

        void OnDrawGizmos()
        {
            if (dims.x == 0) return;

            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Color.yellow;

            Vector3 gridSizeLocal = new Vector3(dims.x, dims.y, dims.z) * GRID_SCALE;
            Gizmos.DrawWireCube(Vector3.zero, gridSizeLocal);
        }
    }
}