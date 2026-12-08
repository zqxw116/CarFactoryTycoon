#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;

// Editor-only diagnostics on the object the user actually selects. The preview
// never applies wash; green points come from the last real Spray call.
public sealed class WashGunDebugGizmo : MonoBehaviour
{
    FirstProductionLoop loop;
    double nextPreview;
    Ray previewRay;
    Vector3 previewHit;
    float previewRange;
    bool hasSample, contact, blocked;

    public void Bind(FirstProductionLoop owner) { loop=owner; }

    void LateUpdate()
    {
        if(!Application.isPlaying || !loop || Selection.activeGameObject!=gameObject)return;
        double now=EditorApplication.timeSinceStartup;
        if(now<nextPreview)return;
        nextPreview=now+.25;
        contact=loop.EditorPreviewWashRay(out previewRay,out previewRange,out previewHit,out blocked);
        hasSample=previewRange>0;
    }

    void OnDrawGizmosSelected()
    {
        if(!Application.isPlaying || !loop || !hasSample)return;
        Gizmos.color=blocked?Color.red:Color.cyan;
        Gizmos.DrawLine(previewRay.origin,previewRay.GetPoint(previewRange));
        if(contact){Gizmos.color=blocked?Color.red:new Color(1f,.7f,0f);Gizmos.DrawWireSphere(previewHit,.07f);}
        Handles.Label(previewRay.origin,blocked?"Current ray: blocked":contact?"Current ray: surface contact":"Current ray: miss");
        Handles.Label(previewRay.origin+Vector3.up*.12f,"Green points: last actual spray (may be older)");
        loop.EditorDrawEmissionGuide();
        loop.EditorDrawLastWashShots();
    }
}
#endif
