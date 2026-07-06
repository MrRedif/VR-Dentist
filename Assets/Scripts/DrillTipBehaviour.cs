using UnityEngine;

public class DrillTipBehaviour : MonoBehaviour
{
    [SerializeField] public Texture3D sdfShape;
    [SerializeField] public Transform drillShapeTransform;
    [SerializeField] public float drillStrength;

    bool isAttachedToDrill = false;

    Transform initialParent;
    Quaternion initialRotation;
    Vector3 initialScale;
    Vector3 initialPosition;

    private void Awake()
    {
        initialParent = transform.parent;
        initialRotation = transform.localRotation;
        initialPosition = transform.localPosition;
        initialScale = transform.localScale;
    }

    public void AttachToDrill(Transform drillTransform)
    {
        transform.parent = drillTransform;
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        isAttachedToDrill = true;
    }

    public void DetachFromDrill()
    {
        transform.parent = initialParent;
        transform.localPosition = initialPosition;
        transform.localRotation = initialRotation;
        transform.localScale = initialScale;
        isAttachedToDrill = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (isAttachedToDrill) return;
        if (other.CompareTag("DrillHead") && other.transform.parent.parent.TryGetComponent(out DrillBehaviour drill))
        {
            drill.AttachTip(this);
        }
    }
}
