using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace MarchingCubes
{
    public struct VoxelData
    {
        public float distance;
        public int materialID;
    }

    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class SDFVisualizer : MonoBehaviour
    {
        [Header("SDF Assets")]
        [SerializeField] private Texture3D _enamelSDF;
        [SerializeField] private Texture3D _dentinSDF;
        [SerializeField] private Texture3D _pulpSDF;
        private Texture3D _drillSDF;

        [Header("Settings")]
        [SerializeField] private float _gridScale = 0.000125f;
        [SerializeField] private int _triangleBudget = 500000;
        [SerializeField] private float _surfaceValue = 0.001f;
        private float _drillStrength = 1.0f;

        [Header("References")]
        [SerializeField] private ComputeShader _builderCompute;
        [SerializeField] private ComputeShader _carverCompute;
        [SerializeField] private Transform _drillTipShapeTransform;
        [SerializeField] private TMPro.TMP_Text _debugText;
        [SerializeField] private Transform _debugNormal;

        // Buffers & Data
        private ComputeBuffer _voxelBuffer;
        private ComputeBuffer _feedbackBuffer;
        private readonly int[] _feedbackData = new int[5];
        private MeshBuilder _builder;
        private Vector3Int _dims;
        private MeshFilter _meshFilter;

        // Shader Kernel IDs
        private int _carveKernel;
        private int _sampleKernel;

        private static readonly int DimsProp = Shader.PropertyToID("Dims");
        private static readonly int VolumeWorldPosProp = Shader.PropertyToID("_VolumeWorldPos");
        private static readonly int VoxelSizeProp = Shader.PropertyToID("_VoxelSize");
        private static readonly int VoxelsProp = Shader.PropertyToID("Voxels");
        private static readonly int DrillLocalToWorldProp = Shader.PropertyToID("_DrillLocalToWorld");
        private static readonly int WorldToDrillMatrixProp = Shader.PropertyToID("_WorldToDrillMatrix");
        private static readonly int FeedbackBufferProp = Shader.PropertyToID("FeedbackBufferInt");
        private static readonly int DrillWorldPosProp = Shader.PropertyToID("_DrillWorldPos");
        private static readonly int DrillStrengthProp = Shader.PropertyToID("DrillStrength");

        private void Awake()
        {
            _meshFilter = GetComponent<MeshFilter>();
        }

        private void Start()
        {
            if (!ValidateAssets()) return;

            InitializeDimensions();
            InitializeBuffers();
            InitializeShaders();
        }

        private bool ValidateAssets()
        {
            if (_enamelSDF && _dentinSDF && _pulpSDF) return true;
            Debug.LogError("SDF katmanlarý eksik!");
            return false;
        }

        private void InitializeDimensions()
        {
            _dims = new Vector3Int(_enamelSDF.width, _enamelSDF.height, _enamelSDF.depth);
        }

        private void InitializeBuffers()
        {
            int voxelCount = _dims.x * _dims.y * _dims.z;
            _voxelBuffer = new ComputeBuffer(voxelCount, sizeof(float) + sizeof(int)); // 8 bytes

            // Baþlangýç verilerini hazýrla
            VoxelData[] initialData = PrepareInitialVoxelData(voxelCount);
            _voxelBuffer.SetData(initialData);

            _feedbackBuffer = new ComputeBuffer(5, sizeof(int));
            _builder = new MeshBuilder(_dims, _triangleBudget, _builderCompute);
        }

        private VoxelData[] PrepareInitialVoxelData(int count)
        {
            Color[] ePix = _enamelSDF.GetPixels();
            Color[] dPix = _dentinSDF.GetPixels();
            Color[] pPix = _pulpSDF.GetPixels();
            VoxelData[] data = new VoxelData[count];

            for (int i = 0; i < count; i++)
            {
                float eDist = -ePix[i].r;
                float dDist = -dPix[i].r;
                float pDist = -pPix[i].r;

                data[i].distance = Mathf.Max(eDist, Mathf.Max(dDist, pDist));

                if (pDist > 0) data[i].materialID = 3;      // Pulp
                else if (dDist > 0) data[i].materialID = 2; // Dentin
                else if (eDist > 0) data[i].materialID = 1; // Enamel
                else data[i].materialID = 0;                // Air
            }
            return data;
        }

        private void InitializeShaders()
        {
            _carveKernel = _carverCompute.FindKernel("Carve");
            _sampleKernel = _carverCompute.FindKernel("Sample");

            if (_drillSDF != null)
            {
                _carverCompute.SetTexture(_carveKernel, "_DrillSDFTexture", _drillSDF);
                _carverCompute.SetTexture(_sampleKernel, "_DrillSDFTexture", _drillSDF);
            }
        }

        private void Update()
        {
            if (_voxelBuffer == null || _drillTipShapeTransform == null || _drillSDF == null)
                return;

            RunComputeKernels();
            ProcessFeedbackAndHaptics();
            RenderFinalMesh();
        }

        private void RunComputeKernels()
        {
            _feedbackBuffer.SetData(new int[] { 0, 0, 0, 0, 0 });
            Vector3 volumeCorner = transform.position - (Vector3.Scale((Vector3)_dims, Vector3.one * _gridScale) * 0.5f);

            // Ortak Parametreler
            _carverCompute.SetInts(DimsProp, _dims.x, _dims.y, _dims.z);
            _carverCompute.SetVector(VolumeWorldPosProp, volumeCorner);
            _carverCompute.SetFloat(VoxelSizeProp, _gridScale);

            // 1. Sample Kernel (Geri bildirim için)
            _carverCompute.SetBuffer(_sampleKernel, VoxelsProp, _voxelBuffer);
            _carverCompute.SetMatrix(DrillLocalToWorldProp, _drillTipShapeTransform.localToWorldMatrix);
            _carverCompute.SetBuffer(_sampleKernel, FeedbackBufferProp, _feedbackBuffer);
            _carverCompute.SetVector(DrillWorldPosProp, _drillTipShapeTransform.position);
            _carverCompute.Dispatch(_sampleKernel, 8, 8, 8);

            // 2. Carve Kernel (Aþýndýrma için)
            _carverCompute.SetBuffer(_carveKernel, VoxelsProp, _voxelBuffer);
            _carverCompute.SetMatrix(WorldToDrillMatrixProp, _drillTipShapeTransform.worldToLocalMatrix);
            _carverCompute.SetFloat(DrillStrengthProp, _drillStrength * Time.deltaTime);
            _carverCompute.Dispatch(_carveKernel, Mathf.CeilToInt(_dims.x / 8f), Mathf.CeilToInt(_dims.y / 8f), Mathf.CeilToInt(_dims.z / 8f));
        }

        private void ProcessFeedbackAndHaptics()
        {
            _feedbackBuffer.GetData(_feedbackData);

            float penetration = _feedbackData[0] / 1000.0f;
            Vector3 normal = new Vector3(_feedbackData[1], _feedbackData[2], _feedbackData[3]).normalized / 1000.0f;
            int matID = _feedbackData[4];

            // Haptic Kontrolü
            float force = matID switch
            {
                1 => 1.0f, // Enamel serttir
                2 => 0.7f, // Dentin biraz daha yumuþak
                3 => 0.4f, // Pulpa (dikkat!)
                _ => 0.1f  // Boþlukta hafif titreþim (isteðe baðlý)
            };

            ControllerHaptics.TriggerVibration(XRNode.RightHand, force, 0.05f);

            // Debug Görselleþtirme
            if (_debugNormal)
            {
                _debugNormal.position = _drillTipShapeTransform.position;
                _debugNormal.up = normal;
            }

            if (_debugText)
                _debugText.text = $"Mat: {matID} | Pen: {penetration:F3}\nNormal: {normal}";
        }

        private void RenderFinalMesh()
        {
            _builder.BuildIsosurface(_voxelBuffer, _surfaceValue, _gridScale);
            _meshFilter.sharedMesh = _builder.Mesh;
        }

        public void ResetVolume()
        {
            if (_voxelBuffer == null) return;

            Debug.Log("Diþ modeli sýfýrlanýyor...");

            int voxelCount = _dims.x * _dims.y * _dims.z;

            VoxelData[] originalData = PrepareInitialVoxelData(voxelCount);
            _voxelBuffer.SetData(originalData);
            RenderFinalMesh();
            _feedbackBuffer.SetData(new int[] { 0, 0, 0, 0, 0 });
        }
        public void UpdateGridScale(float newScale)
        {
            if (newScale <= 0)
            {
                Debug.LogWarning("Grid Scale 0'dan büyük olmalýdýr!");
                return;
            }

            _gridScale = newScale;
            if (_voxelBuffer != null && _builder != null)
            {
                RenderFinalMesh();
            }

            Debug.Log($"Grid Scale güncellendi: {_gridScale}");
        }

        public void ChangeDrill(DrillTipBehaviour tip)
        {
            _drillSDF = tip.sdfShape;
            _drillStrength = tip.drillStrength;
            _drillTipShapeTransform = tip.drillShapeTransform;
            _carverCompute.SetTexture(_carveKernel, "_DrillSDFTexture", _drillSDF);
            _carverCompute.SetTexture(_sampleKernel, "_DrillSDFTexture", _drillSDF);
        }

        private void OnDestroy()
        {
            _voxelBuffer?.Dispose();
            _feedbackBuffer?.Dispose();
            _builder?.Dispose();
        }

        private void OnDrawGizmos()
        {
            if (_dims.x == 0) return;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(Vector3.zero, (Vector3)_dims * _gridScale);
        }
    }
}