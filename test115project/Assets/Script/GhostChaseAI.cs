using UnityEngine;

[DisallowMultipleComponent]
public class GhostChaseAI : MonoBehaviour
{
    [Header("玩家偵測")]
    [SerializeField] private Transform target;
    [SerializeField] private string targetTag = "Player";
    [SerializeField, Min(0f)] private float detectionRange = 6f;
    [SerializeField, Min(0.1f)] private float loseChaseDistance = 10f;
    [SerializeField, Min(0.05f)] private float targetSearchInterval = 0.5f;

    [Header("追逐移動")]
    [SerializeField, Min(0f)] private float moveSpeed = 2.5f;
    [SerializeField, Min(0f)] private float stopDistance = 0.1f;

    [Header("動畫與朝向")]
    [SerializeField] private Animator ghostAnimator;
    [SerializeField] private string speedParameterName = "Speed";
    [SerializeField] private bool spriteFacesRightWhenScaleIsPositive = true;

    private Rigidbody2D body;
    private Vector3 initialScale;
    private bool isChasing;
    private bool isMoving;
    private float targetSearchTimer;
    private int speedParameterHash;

    public bool IsChasing => isChasing;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        if (body == null) body = gameObject.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Dynamic;
        body.gravityScale = 0f;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;

        if (ghostAnimator == null) ghostAnimator = GetComponent<Animator>();
        initialScale = transform.localScale;
        speedParameterHash = Animator.StringToHash(speedParameterName);
    }

    private void OnEnable()
    {
        ResetChase();
    }

    private void OnValidate()
    {
        detectionRange = Mathf.Max(0f, detectionRange);
        loseChaseDistance = Mathf.Max(detectionRange + 0.1f, loseChaseDistance);
        targetSearchInterval = Mathf.Max(0.1f, targetSearchInterval);
        moveSpeed = Mathf.Max(0f, moveSpeed);
        stopDistance = Mathf.Max(0f, stopDistance);
    }

    private void FixedUpdate()
    {
        if (target == null)
        {
            targetSearchTimer -= Time.fixedDeltaTime;
            if (targetSearchTimer <= 0f)
            {
                FindTarget();
                targetSearchTimer = targetSearchInterval;
            }
        }

        if (target == null)
        {
            isChasing = false;
            SetMoving(false);
            return;
        }

        Vector2 currentPosition = body.position;
        Vector2 targetPosition = target.position;
        Vector2 toTarget = targetPosition - currentPosition;
        float distance = toTarget.magnitude;

        if (!isChasing && distance <= detectionRange)
            isChasing = true;
        else if (isChasing && distance >= loseChaseDistance)
            isChasing = false;

        if (!isChasing || distance <= stopDistance || moveSpeed <= 0f)
        {
            SetMoving(false);
            return;
        }

        Vector2 direction = toTarget / distance;
        body.MovePosition(currentPosition + direction * moveSpeed * Time.fixedDeltaTime);
        UpdateFacing(direction.x);
        SetMoving(true);
    }

    private void FindTarget()
    {
        if (string.IsNullOrWhiteSpace(targetTag)) return;
        GameObject player = GameObject.FindGameObjectWithTag(targetTag);
        if (player != null) target = player.transform;
    }

    private void UpdateFacing(float horizontalDirection)
    {
        if (Mathf.Abs(horizontalDirection) < 0.001f) return;

        bool movingRight = horizontalDirection > 0f;
        float xSign = movingRight == spriteFacesRightWhenScaleIsPositive ? 1f : -1f;
        transform.localScale = new Vector3(xSign * Mathf.Abs(initialScale.x), initialScale.y, initialScale.z);
    }

    private void SetMoving(bool moving)
    {
        isMoving = moving;
        if (ghostAnimator == null) return;

        ghostAnimator.SetFloat(speedParameterHash, moving ? 1f : 0f);
    }

    public void ResetChase()
    {
        isChasing = false;
        isMoving = false;
        targetSearchTimer = 0f;
        transform.localScale = initialScale;
        if (ghostAnimator != null)
            ghostAnimator.SetFloat(speedParameterHash, 0f);
    }
}
