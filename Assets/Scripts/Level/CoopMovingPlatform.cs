using Mirror;
using UnityEngine;

/// <summary>
/// Deterministic NetworkTime-driven moving platform so Host and Clients stay synchronized without transform jitter.
/// </summary>
public class CoopMovingPlatform : NetworkBehaviour
{
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [Header("Motion Settings")]
    [SerializeField] private Vector3 localOffsetB = new Vector3(7.8f, 0f, 0f);
    [SerializeField] private float speed = 0.28f;
    [SerializeField] private float phaseOffset = 0f;

    [Header("Visual")]
    [SerializeField] private Color platformColor = new Color(0.95f, 0.75f, 0.20f, 1f);

    private Vector3 startPosition;
    private MaterialPropertyBlock propBlock;
    private bool initialized;

    private void Awake()
    {
        EnsureInitialized();
        UpdatePlatformPosition();
    }

    private void FixedUpdate()
    {
        UpdatePlatformPosition();
    }

    private void Update()
    {
        UpdatePlatformPosition();
    }

    private void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;

        startPosition = transform.position;
        propBlock = new MaterialPropertyBlock();

        Renderer rend = GetComponent<Renderer>();
        if (rend != null)
        {
            rend.GetPropertyBlock(propBlock);
            propBlock.SetColor(ColorId, platformColor);
            propBlock.SetColor(BaseColorId, platformColor);
            rend.SetPropertyBlock(propBlock);
        }
    }

    private void UpdatePlatformPosition()
    {
        if (!initialized) return;

        double netTime = (NetworkClient.active || NetworkServer.active)
            ? NetworkTime.time
            : Time.timeAsDouble;

        float ping = Mathf.PingPong((float)netTime * speed + phaseOffset, 1f);
        float smooth = Mathf.SmoothStep(0f, 1f, ping);
        transform.position = Vector3.Lerp(startPosition, startPosition + localOffsetB, smooth);
    }
}
