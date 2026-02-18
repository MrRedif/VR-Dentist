using UnityEngine;

namespace MarchingCubes
{

    [RequireComponent(typeof(MeshFilter))]
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class SDFVisualizer : MonoBehaviour
    {
        [SerializeField] Texture3D _enamelSDF;
        [SerializeField] Texture3D _dentinSDF;
        [SerializeField] Texture3D _pulpSDF;
        const float GRID_SCALE = 0.00025f;
        [SerializeField] int _triangleBudget = 500000;
        [SerializeField] float surfaceValue = 0.001f;

        [SerializeField] ComputeShader builderCompute = null;

        ComputeBuffer voxelBuffer;
        ComputeBuffer feedbackBuffer;
        float[] feedbackData = new float[5];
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
                voxelData[i].distance = eDist;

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
            feedbackBuffer = new ComputeBuffer(5, sizeof(float));
            builder = new MeshBuilder(dims, _triangleBudget, builderCompute);

            Debug.Log($"Multi-Layer SDF Initialized: {dims.x}x{dims.y}x{dims.z}");
        }

        void Update()
        {
            if (voxelBuffer == null) return;
            Vector3 drillPos01 = CalculateDrillPos();

            int sampleKernel = _carverCompute.FindKernel("Sample");
            _carverCompute.SetBuffer(sampleKernel, "Voxels", voxelBuffer);
            _carverCompute.SetInts("Dims", dims.x, dims.y, dims.z);
            _carverCompute.SetVector("DrillPos", drillPos01);
            _carverCompute.SetBuffer(sampleKernel, "FeedbackBuffer", feedbackBuffer);
            _carverCompute.Dispatch(sampleKernel, 1, 1, 1);
            feedbackBuffer.GetData(feedbackData);

            int carveKern = _carverCompute.FindKernel("Carve");
            _carverCompute.SetBuffer(carveKern, "Voxels", voxelBuffer);
            _carverCompute.SetInts("Dims", dims.x, dims.y, dims.z);
            _carverCompute.SetVector("DrillPos", drillPos01);
            _carverCompute.SetFloat("DrillRadius", _drillRadius);
            _carverCompute.SetFloat("DrillStrength", _drillStrength * Time.deltaTime);
            _carverCompute.Dispatch(carveKern, Mathf.CeilToInt(dims.x / 8f), Mathf.CeilToInt(dims.y / 8f), Mathf.CeilToInt(dims.z / 8f));



            float depth = feedbackData[0];
            Vector3 surfaceNormal = new Vector3(feedbackData[1], feedbackData[2], feedbackData[3]);
            int materialID = (int)feedbackData[4];

            Debug.Log($"Depth: {depth:F4}, Normal: {surfaceNormal}, MaterialID: {materialID}");


            float strength = 0.2f;
            if(materialID == 1) strength = 0.7f; // Stronger feedback for enamel
            else if(materialID == 2) strength = 0.5f; // Medium feedback for dentin
            else if(materialID == 3) strength = 0.3f; // Lighter feedback for pulp
            ControllerHaptics.TriggerVibration(UnityEngine.XR.XRNode.RightHand, strength, 0.1f);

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
            if (dims.x == 0 || _drillTipVisual == null) return;

            // 1. Draw the Voxel Grid Boundary (Yellow)
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Color.yellow;
            Vector3 gridSizeLocal = (Vector3)dims * GRID_SCALE;
            Gizmos.DrawWireCube(Vector3.zero, gridSizeLocal);

            // 2. Draw the Drill in World Space (Cyan/Wire)
            // This shows where the actual carving happens
            Gizmos.matrix = Matrix4x4.identity; // Reset matrix for world space drawing
            Gizmos.color = Color.cyan;
            // Note: _drillRadius is usually in 0-1 voxel space in the shader, 
            // so we multiply by the world size to see it correctly in the scene.
            float drillWorldRadius = _drillRadius * gridSizeLocal.x;
            Gizmos.DrawWireSphere(_drillTipVisual.position, drillWorldRadius);

            // 3. Draw the Sample Point (Red)
            // This is the point we calculated in CalculateDrillPos()
            Vector3 drillPos01 = CalculateDrillPos();

            // Map 0-1 back to the local box [-0.5 to 0.5 range]
            Vector3 debugLocalPos = new Vector3(
                (drillPos01.x - 0.5f) * gridSizeLocal.x,
                (drillPos01.y - 0.5f) * gridSizeLocal.y,
                (drillPos01.z - 0.5f) * gridSizeLocal.z
            );

            // Set matrix back to local to draw the red dot relative to the tooth
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Color.red;
            Gizmos.DrawSphere(debugLocalPos, 0.001f);
        }
    }
}