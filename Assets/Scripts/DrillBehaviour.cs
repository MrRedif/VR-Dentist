using MarchingCubes;
using UnityEngine;

public class DrillBehaviour : MonoBehaviour
{
    [SerializeField] Transform drillAttachPoint;
    [SerializeField] SDFVisualizer sdf;
    DrillTipBehaviour tip;

    public void AttachTip(DrillTipBehaviour newTip)
    {
        if (tip != null)
        {
            tip.DetachFromDrill();
        }
        tip = newTip;
        tip.AttachToDrill(drillAttachPoint);
        sdf.ChangeDrill(tip);
    }
}
