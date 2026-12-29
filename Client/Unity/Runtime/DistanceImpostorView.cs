using UnityEngine;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Mobile distance impostor: far objects use one of ten authored angle sprites;
    /// nearby objects swap to their full 3D model. Assign original/licensed assets.
    /// </summary>
    public sealed class DistanceImpostorView : MonoBehaviour
    {
        private const int RequiredAngleCount = 10;

        [Header("View assets")]
        [SerializeField] private Camera viewCamera;
        [SerializeField] private GameObject detailModel;
        [SerializeField] private SpriteRenderer impostorRenderer;
        [SerializeField] private Sprite[] angleSprites = new Sprite[RequiredAngleCount];

        [Header("Distance thresholds")]
        [SerializeField, Min(1f)] private float fullModelDistance = 35f;
        [SerializeField, Min(1f)] private float impostorCullDistance = 260f;
        [SerializeField, Range(0.05f, 1f)] private float refreshInterval = 0.2f;

        private float nextRefreshTime;
        private int lastSpriteIndex = -1;

        private void Awake()
        {
            if (viewCamera == null)
            {
                viewCamera = Camera.main;
            }

            ApplyVisibility(useModel: false, visible: false);
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime < nextRefreshTime)
            {
                return;
            }

            nextRefreshTime = Time.unscaledTime + Mathf.Max(0.05f, refreshInterval);
            if (viewCamera == null)
            {
                viewCamera = Camera.main;
                if (viewCamera == null)
                {
                    ApplyVisibility(useModel: false, visible: false);
                    return;
                }
            }

            var cameraOffset = viewCamera.transform.position - transform.position;
            var distanceSquared = cameraOffset.sqrMagnitude;
            var fullModelDistanceSquared = fullModelDistance * fullModelDistance;
            var impostorCullDistanceSquared = impostorCullDistance * impostorCullDistance;
            if (distanceSquared <= fullModelDistanceSquared)
            {
                ApplyVisibility(useModel: true, visible: true);
                return;
            }

            if (distanceSquared > impostorCullDistanceSquared)
            {
                ApplyVisibility(useModel: false, visible: false);
                return;
            }

            ApplyVisibility(useModel: false, visible: true);
            UpdateImpostorAngle();
        }

        private void ApplyVisibility(bool useModel, bool visible)
        {
            if (detailModel != null && detailModel.activeSelf != (useModel && visible))
            {
                detailModel.SetActive(useModel && visible);
            }

            if (impostorRenderer != null)
            {
                var shouldShowImpostor = visible && !useModel;
                if (impostorRenderer.enabled != shouldShowImpostor)
                {
                    impostorRenderer.enabled = shouldShowImpostor;
                }
            }

        }

        private void UpdateImpostorAngle()
        {
            if (impostorRenderer == null ||
                angleSprites == null ||
                angleSprites.Length < RequiredAngleCount)
            {
                return;
            }

            var toCamera = viewCamera.transform.position - transform.position;
            toCamera.y = 0f;
            if (toCamera.sqrMagnitude < 0.001f)
            {
                return;
            }

            var cameraDirection = toCamera.normalized;
            var signedAngle = Vector3.SignedAngle(
                transform.forward,
                cameraDirection,
                Vector3.up);
            var normalizedAngle = Mathf.Repeat(signedAngle + 360f, 360f);
            var slice = 360f / RequiredAngleCount;
            var spriteIndex = Mathf.RoundToInt(normalizedAngle / slice) % RequiredAngleCount;

            if (spriteIndex != lastSpriteIndex)
            {
                impostorRenderer.sprite = angleSprites[spriteIndex];
                lastSpriteIndex = spriteIndex;
            }

            impostorRenderer.transform.rotation =
                Quaternion.LookRotation(cameraDirection, Vector3.up);
        }

        private void OnValidate()
        {
            fullModelDistance = Mathf.Max(1f, fullModelDistance);
            impostorCullDistance = Mathf.Max(fullModelDistance + 1f, impostorCullDistance);
            refreshInterval = Mathf.Clamp(refreshInterval, 0.05f, 1f);
            if (angleSprites == null || angleSprites.Length != RequiredAngleCount)
            {
                var replacement = new Sprite[RequiredAngleCount];
                if (angleSprites != null)
                {
                    for (var index = 0; index < Mathf.Min(
                        angleSprites.Length, replacement.Length); index++)
                    {
                        replacement[index] = angleSprites[index];
                    }
                }

                angleSprites = replacement;
            }
        }
    }
}
