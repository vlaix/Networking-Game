using Mirror;
using UnityEngine;

/// <summary>
/// Simultaneous dual-switch puzzle: both Upper and Lower plates must be occupied at once to unlock the Vault Gate and bridge.
/// </summary>
public class CoopDualSwitch : NetworkBehaviour
{
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [Header("Switch Plates")]
    [SerializeField] private Transform plateAOrigin;
    [SerializeField] private Transform plateATop;
    [SerializeField] private Renderer plateARenderer;

    [SerializeField] private Transform plateBOrigin;
    [SerializeField] private Transform plateBTop;
    [SerializeField] private Renderer plateBRenderer;

    [Header("Vault Gate & Bridge")]
    [SerializeField] private Transform vaultGateTransform;
    [SerializeField] private Renderer vaultGateRenderer;
    [SerializeField] private float vaultGateOpenOffsetY = 6.0f;
    [SerializeField] private GameObject[] bridgeSegments;
    [SerializeField] private float bridgeRiseOffsetY = -2.5f;
    [SerializeField] private float animSpeed = 6f;

    [Header("Colors")]
    [SerializeField] private Color unpressedColor = new Color(0.90f, 0.28f, 0.28f, 1f);
    [SerializeField] private Color waitingPartnerColor = new Color(0.96f, 0.72f, 0.12f, 1f);
    [SerializeField] private Color unlockedColor = new Color(0.10f, 0.80f, 0.35f, 1f);
    [SerializeField] private Color bridgeColor = new Color(0.22f, 0.68f, 0.92f, 1f);
    [SerializeField] private Color gateLockedColor = new Color(0.75f, 0.20f, 0.25f, 1f);

    [Header("Detection")]
    [SerializeField] private Vector3 plateHalfExtents = new Vector3(1.1f, 0.7f, 1.2f);
    [SerializeField] private float pressedOffsetY = -0.07f;

    [SyncVar(hook = nameof(OnPlateChanged))]
    private bool plateAPressed;

    [SyncVar(hook = nameof(OnPlateChanged))]
    private bool plateBPressed;

    [SyncVar(hook = nameof(OnUnlockedChanged))]
    private bool isUnlocked;

    public bool IsUnlocked => isUnlocked;
    public bool IsPlateAPressed => plateAPressed;
    public bool IsPlateBPressed => plateBPressed;

    private Vector3 plateAInitialLocalPos;
    private Vector3 plateBInitialLocalPos;
    private Vector3 gateInitialLocalPos;
    private Vector3[] bridgeTargetLocalPos;
    private BoxCollider[] bridgeColliders;
    private Renderer[] bridgeRenderers;
    private MaterialPropertyBlock propBlock;
    private bool initialized;

    private void Awake()
    {
        EnsureInitialized();
        ApplyStateImmediate();
    }

    public override void OnStartServer()
    {
        EnsureInitialized();
        ApplyStateImmediate();
    }

    public override void OnStartClient()
    {
        EnsureInitialized();
        ApplyStateImmediate();
    }

    private void FixedUpdate()
    {
        if (!isServer || isUnlocked) return;

        bool a = IsPlayerOverOrigin(plateAOrigin);
        bool b = IsPlayerOverOrigin(plateBOrigin);
        ServerCheckPlates(a, b);
    }

    public void ServerCheckPlates(bool aPressed, bool bPressed)
    {
        if (!isServer) return;

        bool changed = (plateAPressed != aPressed) || (plateBPressed != bPressed);
        plateAPressed = aPressed;
        plateBPressed = bPressed;

        if (!isUnlocked && aPressed && bPressed)
        {
            isUnlocked = true;
            SetBridgeEnabled(true);
            UpdatePlateAndGateColors();
        }
        else if (changed)
        {
            UpdatePlateAndGateColors();
        }
    }

    private void Update()
    {
        if (!initialized) return;

        if (plateATop != null)
        {
            bool aDown = plateAPressed || isUnlocked;
            Vector3 target = plateAInitialLocalPos + (aDown ? new Vector3(0f, pressedOffsetY, 0f) : Vector3.zero);
            plateATop.localPosition = Vector3.Lerp(plateATop.localPosition, target, animSpeed * Time.deltaTime);
        }

        if (plateBTop != null)
        {
            bool bDown = plateBPressed || isUnlocked;
            Vector3 target = plateBInitialLocalPos + (bDown ? new Vector3(0f, pressedOffsetY, 0f) : Vector3.zero);
            plateBTop.localPosition = Vector3.Lerp(plateBTop.localPosition, target, animSpeed * Time.deltaTime);
        }

        if (vaultGateTransform != null)
        {
            Vector3 target = gateInitialLocalPos + (isUnlocked ? new Vector3(0f, vaultGateOpenOffsetY, 0f) : Vector3.zero);
            vaultGateTransform.localPosition = Vector3.Lerp(vaultGateTransform.localPosition, target, animSpeed * Time.deltaTime);
        }

        if (isUnlocked && bridgeSegments != null)
        {
            for (int i = 0; i < bridgeSegments.Length; i++)
            {
                if (bridgeSegments[i] == null) continue;
                bridgeSegments[i].transform.localPosition = Vector3.Lerp(
                    bridgeSegments[i].transform.localPosition,
                    bridgeTargetLocalPos[i],
                    animSpeed * Time.deltaTime);
            }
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

    private void OnPlateChanged(bool oldValue, bool newValue)
    {
        EnsureInitialized();
        UpdatePlateAndGateColors();
    }

    private void OnUnlockedChanged(bool oldValue, bool newValue)
    {
        EnsureInitialized();
        if (newValue)
        {
            SetBridgeEnabled(true);
            UpdatePlateAndGateColors();
        }
        else
        {
            ApplyStateImmediate();
        }
    }

    private void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;

        propBlock = new MaterialPropertyBlock();

        if (plateATop != null) plateAInitialLocalPos = plateATop.localPosition;
        if (plateBTop != null) plateBInitialLocalPos = plateBTop.localPosition;
        if (vaultGateTransform != null) gateInitialLocalPos = vaultGateTransform.localPosition;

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

    private void ApplyStateImmediate()
    {
        UpdatePlateAndGateColors();

        if (plateATop != null)
        {
            bool aDown = plateAPressed || isUnlocked;
            plateATop.localPosition = plateAInitialLocalPos + (aDown ? new Vector3(0f, pressedOffsetY, 0f) : Vector3.zero);
        }

        if (plateBTop != null)
        {
            bool bDown = plateBPressed || isUnlocked;
            plateBTop.localPosition = plateBInitialLocalPos + (bDown ? new Vector3(0f, pressedOffsetY, 0f) : Vector3.zero);
        }

        if (vaultGateTransform != null)
        {
            vaultGateTransform.localPosition = gateInitialLocalPos + (isUnlocked ? new Vector3(0f, vaultGateOpenOffsetY, 0f) : Vector3.zero);
        }

        SetBridgeEnabled(isUnlocked);

        if (bridgeSegments == null) return;
        for (int i = 0; i < bridgeSegments.Length; i++)
        {
            if (bridgeSegments[i] == null) continue;
            bridgeSegments[i].transform.localPosition = isUnlocked
                ? bridgeTargetLocalPos[i]
                : bridgeTargetLocalPos[i] + Vector3.up * bridgeRiseOffsetY;
        }
    }

    private void UpdatePlateAndGateColors()
    {
        Color colorA = isUnlocked ? unlockedColor : (plateAPressed ? waitingPartnerColor : unpressedColor);
        Color colorB = isUnlocked ? unlockedColor : (plateBPressed ? waitingPartnerColor : unpressedColor);
        ApplyTint(plateARenderer, colorA);
        ApplyTint(plateBRenderer, colorB);
        ApplyTint(vaultGateRenderer, isUnlocked ? unlockedColor : gateLockedColor);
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
