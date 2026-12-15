using Mirror;
using UnityEngine;

/// <summary>
/// Server-authoritative hold-to-open vertical gate with a far-side permanent latch plate.
/// One player holds the gate open for a partner, who then steps on the latch plate to free both players.
/// </summary>
public class CoopHoldGate : NetworkBehaviour
{
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [Header("Hold Plate (Before Gate)")]
    [SerializeField] private Transform holdPlateOrigin;
    [SerializeField] private Transform holdPlateTop;
    [SerializeField] private Renderer holdPlateRenderer;

    [Header("Latch Plate (After Gate)")]
    [SerializeField] private Transform latchPlateOrigin;
    [SerializeField] private Transform latchPlateTop;
    [SerializeField] private Renderer latchPlateRenderer;

    [Header("Gate Barrier")]
    [SerializeField] private Transform gateTransform;
    [SerializeField] private Renderer gateRenderer;
    [SerializeField] private float gateOpenOffsetY = 3.8f;
    [SerializeField] private float animSpeed = 6f;

    [Header("Colors")]
    [SerializeField] private Color holdUnpressedColor = new Color(0.95f, 0.55f, 0.10f, 1f);
    [SerializeField] private Color latchUnpressedColor = new Color(0.20f, 0.72f, 0.94f, 1f);
    [SerializeField] private Color activeGreenColor = new Color(0.10f, 0.80f, 0.35f, 1f);
    [SerializeField] private Color gateClosedColor = new Color(0.82f, 0.22f, 0.22f, 1f);
    [SerializeField] private Color gateOpenColor = new Color(0.18f, 0.72f, 0.58f, 1f);

    [Header("Detection")]
    [SerializeField] private Vector3 plateHalfExtents = new Vector3(1.0f, 0.7f, 1.2f);
    [SerializeField] private float pressedOffsetY = -0.07f;

    [SyncVar(hook = nameof(OnStateChanged))]
    private bool isHeldOpen;

    [SyncVar(hook = nameof(OnStateChanged))]
    private bool isPermanentlyOpen;

    public bool IsGateOpen => isHeldOpen || isPermanentlyOpen;
    public bool IsPermanentlyOpen => isPermanentlyOpen;

    private Vector3 holdPlateInitialLocalPos;
    private Vector3 latchPlateInitialLocalPos;
    private Vector3 gateInitialLocalPos;
    private MaterialPropertyBlock propBlock;
    private bool initialized;

    private void Awake()
    {
        EnsureInitialized();
        ApplyVisualStateImmediate();
    }

    public override void OnStartServer()
    {
        EnsureInitialized();
        ApplyVisualStateImmediate();
    }

    public override void OnStartClient()
    {
        EnsureInitialized();
        ApplyVisualStateImmediate();
    }

    private void FixedUpdate()
    {
        if (!isServer) return;

        bool heldNow = IsPlayerOverOrigin(holdPlateOrigin);
        if (heldNow != isHeldOpen)
        {
            isHeldOpen = heldNow;
            ApplyPlateColors();
        }

        if (!isPermanentlyOpen && IsPlayerOverOrigin(latchPlateOrigin))
        {
            isPermanentlyOpen = true;
            ApplyPlateColors();
        }
    }

    private void Update()
    {
        if (!initialized) return;

        if (holdPlateTop != null)
        {
            bool holdDown = isHeldOpen || isPermanentlyOpen;
            Vector3 target = holdPlateInitialLocalPos + (holdDown ? new Vector3(0f, pressedOffsetY, 0f) : Vector3.zero);
            holdPlateTop.localPosition = Vector3.Lerp(holdPlateTop.localPosition, target, animSpeed * Time.deltaTime);
        }

        if (latchPlateTop != null)
        {
            Vector3 target = latchPlateInitialLocalPos + (isPermanentlyOpen ? new Vector3(0f, pressedOffsetY, 0f) : Vector3.zero);
            latchPlateTop.localPosition = Vector3.Lerp(latchPlateTop.localPosition, target, animSpeed * Time.deltaTime);
        }

        if (gateTransform != null)
        {
            Vector3 target = gateInitialLocalPos + (IsGateOpen ? new Vector3(0f, gateOpenOffsetY, 0f) : Vector3.zero);
            gateTransform.localPosition = Vector3.Lerp(gateTransform.localPosition, target, animSpeed * Time.deltaTime);
        }
    }

    private bool IsPlayerOverOrigin(Transform origin)
    {
        if (origin == null) return false;

        Collider[] hits = Physics.OverlapBox(origin.position + Vector3.up * 0.4f, plateHalfExtents, origin.rotation);
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] != null && hits[i].GetComponent<PlayerController>() != null)
            {
                return true;
            }
        }

        Vector3 center = origin.position + Vector3.up * 0.5f;
        foreach (NetworkConnectionToClient conn in NetworkServer.connections.Values)
        {
            if (conn == null || conn.identity == null) continue;
            Vector3 offset = Quaternion.Inverse(origin.rotation) * (conn.identity.transform.position - center);
            if (Mathf.Abs(offset.x) <= plateHalfExtents.x + 0.35f &&
                Mathf.Abs(offset.y) <= plateHalfExtents.y + 0.5f &&
                Mathf.Abs(offset.z) <= plateHalfExtents.z + 0.35f)
            {
                return true;
            }
        }
        return false;
    }

    private void OnStateChanged(bool oldValue, bool newValue)
    {
        EnsureInitialized();
        ApplyPlateColors();
    }

    private void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;

        propBlock = new MaterialPropertyBlock();

        if (holdPlateTop != null) holdPlateInitialLocalPos = holdPlateTop.localPosition;
        if (latchPlateTop != null) latchPlateInitialLocalPos = latchPlateTop.localPosition;
        if (gateTransform != null) gateInitialLocalPos = gateTransform.localPosition;
    }

    private void ApplyVisualStateImmediate()
    {
        ApplyPlateColors();

        if (holdPlateTop != null)
        {
            bool holdDown = isHeldOpen || isPermanentlyOpen;
            holdPlateTop.localPosition = holdPlateInitialLocalPos + (holdDown ? new Vector3(0f, pressedOffsetY, 0f) : Vector3.zero);
        }

        if (latchPlateTop != null)
        {
            latchPlateTop.localPosition = latchPlateInitialLocalPos + (isPermanentlyOpen ? new Vector3(0f, pressedOffsetY, 0f) : Vector3.zero);
        }

        if (gateTransform != null)
        {
            gateTransform.localPosition = gateInitialLocalPos + (IsGateOpen ? new Vector3(0f, gateOpenOffsetY, 0f) : Vector3.zero);
        }
    }

    private void ApplyPlateColors()
    {
        ApplyTint(holdPlateRenderer, (isHeldOpen || isPermanentlyOpen) ? activeGreenColor : holdUnpressedColor);
        ApplyTint(latchPlateRenderer, isPermanentlyOpen ? activeGreenColor : latchUnpressedColor);
        ApplyTint(gateRenderer, IsGateOpen ? gateOpenColor : gateClosedColor);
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
