using UnityEngine;
using UnityEngine.XR;

namespace MarchingCubes
{

    [RequireComponent(typeof(MeshFilter))]
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class SDFVisualizer : MonoBehaviour
    {
        [SerializeField] Texture3D _enamelSDF;
        [SerializeField] Texture3D _dentinSDF;
        [SerializeField] Texture3D _pulpSDF;
        const float GRID_SCALE = 0.000125f;
        [SerializeField] int _triangleBudget = 500000;
        [SerializeField] float surfaceValue = 0.001f;

        [SerializeField] ComputeShader builderCompute = null;

        ComputeBuffer voxelBuffer;
        ComputeBuffer feedbackBuffer;
        int[] feedbackData = new int[5];
        MeshBuilder builder;
        Vector3Int dims;

        [Header("Carving Settings")]
        [SerializeField] Texture3D _drillSDF;
        [SerializeField] ComputeShader _carverCompute;
        [SerializeField] float _drillStrength = 1.0f;

        [SerializeField] Transform _drillTip;

        private int carveKernel;
        private int sampleKernel;
        MeshFilter meshFilter;

        private void Awake()
        {
            meshFilter = GetComponent<MeshFilter>();
        }

        void Start()
        {
            if (_enamelSDF == null || _dentinSDF == null || _pulpSDF == null)
            {
                Debug.LogError("All three SDF layers (Enamel, Dentin, Pulp) must be assigned!");
                return;
            }

            dims = new Vector3Int(_enamelSDF.width, _enamelSDF.height, _enamelSDF.depth);
            int voxelCount = dims.x * dims.y * dims.z;

            //Initialize the GPU Buffer with a stride of 8 bytes (float + int)
            voxelBuffer = new ComputeBuffer(voxelCount, 8);

            Color[] enamelPix = _enamelSDF.GetPixels();
            Color[] dentinPix = _dentinSDF.GetPixels();
            Color[] pulpPix = _pulpSDF.GetPixels();

            VoxelData[] voxelData = new VoxelData[voxelCount];

            for (int i = 0; i < voxelCount; i++)
            {
                // Convert raw distance: VFX Bake tool stores distance where positive = outside.
                float eDist = -enamelPix[i].r;
                float dDist = -dentinPix[i].r;
                float pDist = -pulpPix[i].r;

                // Determine the primary surface distance (The outer boundary)
                float combinedDist = Mathf.Max(eDist, Mathf.Max(dDist, pDist));
                voxelData[i].distance = combinedDist;

                if (pDist > 0)
                {
                    voxelData[i].materialID = 3; // Pulp
                }
                else if (dDist > 0)
                {
                    voxelData[i].materialID = 2; // Dentin
                }
                else if (eDist > 0)
                {
                    voxelData[i].materialID = 1; // Enamel
                }
                else
                {
                    voxelData[i].materialID = 0; // Air
                }
            }

            voxelBuffer.SetData(voxelData);

            // 6. Initialize Feedback and Mesh Builder
            feedbackBuffer = new ComputeBuffer(5, sizeof(int));
            builder = new MeshBuilder(dims, _triangleBudget, builderCompute);

            Debug.Log($"Multi-Layer SDF Initialized: {dims.x}x{dims.y}x{dims.z}");

            carveKernel = _carverCompute.FindKernel("Carve");
            sampleKernel = _carverCompute.FindKernel("Sample");

            // Bind the Texture ONCE
            _carverCompute.SetTexture(carveKernel, "_DrillSDFTexture", _drillSDF);
            _carverCompute.SetTexture(sampleKernel, "_DrillSDFTexture", _drillSDF);
        }

        void Update()
        {
            if (voxelBuffer == null) return;

            // This clears the 'Max' values so we get a fresh sample this frame
            feedbackBuffer.SetData(new int[] { 0, 0, 0, 0, 0 });

            // 1. Prepare Spatial Data
            // Assuming 'this.transform' is the root of your voxel volume
            // We calculate the bottom-left-back corner of the grid in World Space
            Vector3 volumeCorner = transform.position - (Vector3.Scale(new Vector3(dims.x, dims.y, dims.z), Vector3.one * GRID_SCALE) * 0.5f);

            // The drill tip transform (e.g., child of your VR controller)
            Transform tip = _drillTip;

            _carverCompute.SetInts("Dims", dims.x, dims.y, dims.z);
            _carverCompute.SetVector("_VolumeWorldPos", volumeCorner);
            _carverCompute.SetFloat("_VoxelSize", GRID_SCALE);

            // 3. Run Sample Kernel
            _carverCompute.SetBuffer(sampleKernel, "Voxels", voxelBuffer);
            _carverCompute.SetMatrix("_DrillLocalToWorld", tip.localToWorldMatrix);
            _carverCompute.SetBuffer(sampleKernel, "FeedbackBufferInt", feedbackBuffer);
            _carverCompute.SetVector("_DrillWorldPos", tip.position);
            _carverCompute.Dispatch(sampleKernel,
                Mathf.CeilToInt(dims.x / 8f),
                Mathf.CeilToInt(dims.y / 8f),
                Mathf.CeilToInt(dims.z / 8f));
            feedbackBuffer.GetData(feedbackData);

            // 4. Run Carve Kernel
            _carverCompute.SetBuffer(carveKernel, "Voxels", voxelBuffer);
            _carverCompute.SetMatrix("_WorldToDrillMatrix", tip.worldToLocalMatrix);
            _carverCompute.SetFloat("DrillStrength", _drillStrength * Time.deltaTime);

            _carverCompute.Dispatch(carveKernel,
                Mathf.CeilToInt(dims.x / 8f),
                Mathf.CeilToInt(dims.y / 8f),
                Mathf.CeilToInt(dims.z / 8f));


            float penetration = feedbackData[0] / 1000.0f;
            Vector3 surfaceNormal = new Vector3(
                        feedbackData[1] / 1000.0f,
                        feedbackData[2] / 1000.0f,
                        feedbackData[3] / 1000.0f
                        );

            int materialID = feedbackData[4];

            if (materialID > 0)
            {
                // 1. Calculate base strength from material
                float baseStrength = (materialID == 1) ? 1f : 0.7f;

                float hapticForce = baseStrength;
                ControllerHaptics.TriggerVibration(XRNode.RightHand, hapticForce, 0.05f);
            }else
            {
                ControllerHaptics.TriggerVibration(XRNode.RightHand, 0.1f, 0.05f);
            }

            Debug.Log($"Penetration: {penetration}, Normal:{surfaceNormal}, Material:{materialID}");
            builder.BuildIsosurface(voxelBuffer, surfaceValue, GRID_SCALE);
            meshFilter.sharedMesh = builder.Mesh;
        }

        void OnDestroy()
        {
            voxelBuffer?.Dispose();
            builder?.Dispose();
        }

        void OnDrawGizmos()
        {
            if (dims.x == 0) return;

            // 1. Draw the Voxel Grid Boundary (Yellow)
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Color.yellow;
            Vector3 gridSizeLocal = (Vector3)dims * GRID_SCALE;
            Gizmos.DrawWireCube(Vector3.zero, gridSizeLocal);
        }
    }
}