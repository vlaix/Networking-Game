using Mirror;
using UnityEngine;

/// <summary>
/// Server-authoritative cooperative pressure plate that spawns and raises a multi-step bridge across the Level 1 gap.
/// Uses MaterialPropertyBlock for runtime visual feedback without creating or modifying material assets.
/// </summary>
public class CoopPressurePlate : NetworkBehaviour
{
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [Header("Pressure Plate Visual")]
    [SerializeField] private Transform plateTopTransform;
    [SerializeField] private Renderer plateRenderer;
    [SerializeField] private float pressedOffsetY = -0.08f;
    [SerializeField] private Color unpressedColor = new Color(0.95f, 0.55f, 0.10f, 1f);
    [SerializeField] private Color pressedColor = new Color(0.10f, 0.80f, 0.35f, 1f);

    [Header("Bridge Configuration")]
    [SerializeField] private GameObject[] bridgeSegments;
    [SerializeField] private Color bridgeColor = new Color(0.22f, 0.68f, 0.92f, 1f);
    [SerializeField] private float bridgeRiseOffsetY = -2.5f;
    [SerializeField] private float bridgeAnimSpeed = 6f;

    [Header("Optional Finish Pad Tint")]
    [SerializeField] private Renderer finishPadRenderer;
    [SerializeField] private Color finishPadColor = new Color(0.18f, 0.78f, 0.42f, 1f);

    [Header("Optional Hazard Tint")]
    [SerializeField] private Renderer[] hazardRenderers;
    [SerializeField] private Color hazardColor = new Color(0.85f, 0.16f, 0.16f, 1f);

    [Header("Detection")]
    [SerializeField] private Vector3 triggerHalfExtents = new Vector3(1.0f, 0.7f, 1.2f);

    [SyncVar(hook = nameof(OnActivatedChanged))]
    private bool isActivated = false;

    public bool IsActivated => isActivated;

    private Vector3 plateInitialLocalPos;
    private Vector3[] bridgeTargetLocalPos;
    private BoxCollider[] bridgeColliders;
    private Renderer[] bridgeRenderers;
    private MaterialPropertyBlock propBlock;
    private bool initialized;

    private void Awake()
    {
        EnsureInitialized();
        ApplyStateImmediate(isActivated);
    }

    public override void OnStartServer()
    {
        EnsureInitialized();
        ApplyStateImmediate(isActivated);
    }

    public override void OnStartClient()
    {
        EnsureInitialized();
        ApplyStateImmediate(isActivated);
    }

    private void FixedUpdate()
    {
        if (!isServer || isActivated) return;

        Collider[] hits = Physics.OverlapBox(transform.position + Vector3.up * 0.4f, triggerHalfExtents, transform.rotation);
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] != null && hits[i].GetComponent<PlayerController>() != null)
            {
                isActivated = true;
                return;
            }
        }

        Vector3 center = transform.position + Vector3.up * 0.5f;
        foreach (NetworkConnectionToClient conn in NetworkServer.connections.Values)
        {
            if (conn == null || conn.identity == null) continue;
            Vector3 offset = Quaternion.Inverse(transform.rotation) * (conn.identity.transform.position - center);
            if (Mathf.Abs(offset.x) <= triggerHalfExtents.x + 0.35f &&
                Mathf.Abs(offset.y) <= triggerHalfExtents.y + 0.5f &&
                Mathf.Abs(offset.z) <= triggerHalfExtents.z + 0.35f)
            {
                isActivated = true;
                return;
            }
        }
    }

    private void Update()
    {
        if (!initialized) return;

        if (plateTopTransform != null)
        {
            Vector3 targetPlatePos = plateInitialLocalPos + (isActivated ? new Vector3(0f, pressedOffsetY, 0f) : Vector3.zero);
            plateTopTransform.localPosition = Vector3.Lerp(plateTopTransform.localPosition, targetPlatePos, bridgeAnimSpeed * Time.deltaTime);
        }

        if (isActivated && bridgeSegments != null)
        {
            for (int i = 0; i < bridgeSegments.Length; i++)
            {
                if (bridgeSegments[i] == null) continue;
                Transform segT = bridgeSegments[i].transform;
                segT.localPosition = Vector3.Lerp(segT.localPosition, bridgeTargetLocalPos[i], bridgeAnimSpeed * Time.deltaTime);
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        TryActivateFromCollider(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryActivateFromCollider(other);
    }

    private void TryActivateFromCollider(Collider other)
    {
        if (!isServer || isActivated || other == null) return;

        if (other.GetComponent<PlayerController>() != null)
        {
            isActivated = true;
        }
    }

    private void OnActivatedChanged(bool oldValue, bool newValue)
    {
        EnsureInitialized();

        if (newValue)
        {
            ApplyTint(plateRenderer, pressedColor);
            SetBridgeEnabled(true);
        }
        else
        {
            ApplyStateImmediate(false);
        }
    }

    private void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;

        propBlock = new MaterialPropertyBlock();

        if (plateTopTransform != null)
        {
            plateInitialLocalPos = plateTopTransform.localPosition;
        }

        if (finishPadRenderer != null)
        {
            ApplyTint(finishPadRenderer, finishPadColor);
        }

        if (hazardRenderers != null)
        {
            for (int i = 0; i < hazardRenderers.Length; i++)
            {
                ApplyTint(hazardRenderers[i], hazardColor);
            }
        }

        int count = bridgeSegments != null ? bridgeSegments.Length : 0;
        bridgeTargetLocalPos = new Vector3[count];
        bridgeColliders = new BoxCollider[count];
        bridgeRenderers = new Renderer[count];

        for (int i = 0; i < count; i++)
        {
            GameObject seg = bridgeSegments[i];
            if (seg == null) continue;

            bridgeTargetLocalPos[i] = seg.transform.localPosition;
            bridgeColliders[i] = seg.GetComponent<BoxCollider>();
            bridgeRenderers[i] = seg.GetComponent<Renderer>();
            ApplyTint(bridgeRenderers[i], bridgeColor);
        }
    }

    private void ApplyStateImmediate(bool active)
    {
        ApplyTint(plateRenderer, active ? pressedColor : unpressedColor);

        if (plateTopTransform != null)
        {
            plateTopTransform.localPosition = plateInitialLocalPos + (active ? new Vector3(0f, pressedOffsetY, 0f) : Vector3.zero);
        }

        SetBridgeEnabled(active);

        if (bridgeSegments == null) return;
        for (int i = 0; i < bridgeSegments.Length; i++)
        {
            if (bridgeSegments[i] == null) continue;
            bridgeSegments[i].transform.localPosition = active
                ? bridgeTargetLocalPos[i]
                : bridgeTargetLocalPos[i] + Vector3.up * bridgeRiseOffsetY;
        }
    }

    private void SetBridgeEnabled(bool enabledState)
    {
        if (bridgeSegments == null) return;

        for (int i = 0; i < bridgeSegments.Length; i++)
        {
            if (bridgeRenderers[i] != null) bridgeRenderers[i].enabled = enabledState;
            if (bridgeColliders[i] != null) bridgeColliders[i].enabled = enabledState;
        }
    }

    private void ApplyTint(Renderer targetRenderer, Color color)
    {
        if (targetRenderer == null || propBlock == null) return;
        targetRenderer.GetPropertyBlock(propBlock);
        propBlock.SetColor(ColorId, color);
        propBlock.SetColor(BaseColorId, color);
        targetRenderer.SetPropertyBlock(propBlock);
    }
}
