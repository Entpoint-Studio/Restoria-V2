using System;
using System.Collections.Generic;
using UnityEngine;

public class BoneVerletChain : MonoBehaviour
{
    private const float FixedTimeStep = 1f / 60f;
    private const int MaxSubstepsPerFrame = 4;

    [SerializeField] private Transform rootBone;
    [SerializeField] private Transform startAnchor;
    [SerializeField] private Transform endAnchor;
    [SerializeField] private Collider[] bodyColliders;
    [SerializeField] private float chainRadius = 0.004f;
    [SerializeField] private float gravityScale = 1f;
    [SerializeField] private float damping = 0.06f;
    [SerializeField] private int constraintIterations = 30;

    private Transform[] _bones;
    private Vector3[] _positions;
    private Vector3[] _prevPositions;
    private float[] _segmentLengths;
    private Vector3[] _localAxes;
    private float _accumulator;
    private bool _initialized;

    private void Start()
    {
        InitializeChain();
    }

    private void OnEnable()
    {
        _accumulator = 0f;
        if (_initialized)
        {
            ResetStateToAnchors();
        }
    }

    private void LateUpdate()
    {
        if (!_initialized || startAnchor == null || endAnchor == null)
            return;

        float deltaTime = Mathf.Min(Time.deltaTime, FixedTimeStep * MaxSubstepsPerFrame);
        if (deltaTime > 0f)
        {
            _accumulator += deltaTime;
            int substeps = 0;
            while (_accumulator >= FixedTimeStep && substeps < MaxSubstepsPerFrame)
            {
                StepSimulation(FixedTimeStep);
                _accumulator -= FixedTimeStep;
                substeps++;
            }
        }

        int last = _bones.Length - 1;
        _positions[0] = startAnchor.position;
        _positions[last] = endAnchor.position;
        ApplyBoneTransforms();
    }

    private void InitializeChain()
    {
        if (rootBone == null)
            return;

        var boneList = new List<Transform>();
        Transform current = rootBone;
        while (current != null)
        {
            boneList.Add(current);
            if (current.name.EndsWith("_end", StringComparison.Ordinal) || current.childCount == 0)
                break;

            current = current.GetChild(0);
        }

        int count = boneList.Count;
        if (count < 2)
            return;

        _bones = boneList.ToArray();
        _positions = new Vector3[count];
        _prevPositions = new Vector3[count];
        _segmentLengths = new float[count - 1];
        _localAxes = new Vector3[count - 1];

        for (int i = 0; i < count; i++)
        {
            _positions[i] = _bones[i].position;
            _prevPositions[i] = _positions[i];
        }

        for (int i = 0; i < count - 1; i++)
        {
            Vector3 toChild = _bones[i + 1].position - _bones[i].position;
            float length = toChild.magnitude;
            _segmentLengths[i] = length;
            _localAxes[i] = length > 1e-6f
                ? _bones[i].InverseTransformDirection(toChild / length)
                : Vector3.up;
        }

        _initialized = true;
        ResetStateToAnchors();
    }

    private void ResetStateToAnchors()
    {
        if (!_initialized)
            return;

        int count = _bones.Length;
        bool anchorsMatchRest = startAnchor != null && endAnchor != null
            && Vector3.Distance(_bones[0].position, startAnchor.position) <= 0.01f
            && Vector3.Distance(_bones[count - 1].position, endAnchor.position) <= 0.01f;

        if (anchorsMatchRest || startAnchor == null || endAnchor == null)
        {
            for (int i = 0; i < count; i++)
            {
                _positions[i] = _bones[i].position;
            }
        }
        else
        {
            Vector3 startPos = startAnchor.position;
            Vector3 endPos = endAnchor.position;
            float totalLength = 0f;
            for (int i = 0; i < _segmentLengths.Length; i++)
                totalLength += _segmentLengths[i];

            float span = Vector3.Distance(startPos, endPos);
            float sag = Mathf.Sqrt(Mathf.Max(0f, totalLength * totalLength - span * span)) * 0.35f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / (count - 1);
                Vector3 pos = Vector3.Lerp(startPos, endPos, t);
                pos += Vector3.down * (Mathf.Sin(t * Mathf.PI) * sag);
                _positions[i] = pos;
            }
        }

        if (startAnchor != null && endAnchor != null)
        {
            // Settle initial rest curve between anchors without introducing first-frame velocity.
            int iterations = Mathf.Max(1, constraintIterations);
            for (int iter = 0; iter < iterations; iter++)
            {
                _positions[0] = startAnchor.position;
                _positions[count - 1] = endAnchor.position;
                SolveDistanceConstraints(iter);
                ResolveBodyCollisions();
            }

            _positions[0] = startAnchor.position;
            _positions[count - 1] = endAnchor.position;
        }

        for (int i = 0; i < count; i++)
        {
            _prevPositions[i] = _positions[i];
        }

        ApplyBoneTransforms();
    }

    private void StepSimulation(float dt)
    {
        int count = _bones.Length;
        int last = count - 1;
        Vector3 gravityStep = Physics.gravity * (gravityScale * dt * dt);
        float velocityRetention = 1f - Mathf.Clamp01(damping);

        for (int i = 1; i < last; i++)
        {
            Vector3 current = _positions[i];
            Vector3 velocity = (current - _prevPositions[i]) * velocityRetention;
            _prevPositions[i] = current;
            _positions[i] = current + velocity + gravityStep;
        }

        _positions[0] = startAnchor.position;
        _prevPositions[0] = _positions[0];
        _positions[last] = endAnchor.position;
        _prevPositions[last] = _positions[last];

        int iterations = Mathf.Max(1, constraintIterations);
        for (int iter = 0; iter < iterations; iter++)
        {
            _positions[0] = startAnchor.position;
            _positions[last] = endAnchor.position;
            SolveDistanceConstraints(iter);
            ResolveBodyCollisions();
        }

        _positions[0] = startAnchor.position;
        _positions[last] = endAnchor.position;
    }

    private void SolveDistanceConstraints(int iteration)
    {
        int count = _bones.Length;
        int last = count - 1;
        bool reverse = (iteration & 1) != 0;

        for (int step = 0; step < count - 1; step++)
        {
            int i = reverse ? (count - 2 - step) : step;
            Vector3 delta = _positions[i + 1] - _positions[i];
            float distance = delta.magnitude;
            if (distance <= 1e-6f)
                continue;

            float error = (distance - _segmentLengths[i]) / distance;
            bool pinStart = i == 0;
            bool pinEnd = i + 1 == last;

            if (pinStart && pinEnd)
                continue;

            if (pinStart)
            {
                _positions[i + 1] -= delta * error;
            }
            else if (pinEnd)
            {
                _positions[i] += delta * error;
            }
            else
            {
                Vector3 correction = delta * (0.5f * error);
                _positions[i] += correction;
                _positions[i + 1] -= correction;
            }
        }
    }

    private void ResolveBodyCollisions()
    {
        if (bodyColliders == null || bodyColliders.Length == 0)
            return;

        int last = _bones.Length - 1;
        float radius = Mathf.Max(0f, chainRadius);

        for (int c = 0; c < bodyColliders.Length; c++)
        {
            Collider col = bodyColliders[c];
            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy)
                continue;

            for (int i = 1; i < last; i++)
            {
                PushOutFromCollider(ref _positions[i], col, radius);
            }
        }
    }

    private static void PushOutFromCollider(ref Vector3 point, Collider col, float radius)
    {
        Vector3 closest = col.ClosestPoint(point);
        Vector3 offset = point - closest;
        float distSq = offset.sqrMagnitude;

        if (distSq > 1e-10f)
        {
            if (distSq < radius * radius)
            {
                point = closest + (offset / Mathf.Sqrt(distSq)) * radius;
            }
            return;
        }

        // ClosestPoint returns the input point when inside the collider; push out from its local spine/center.
        if (col is SphereCollider sphere)
        {
            Transform t = sphere.transform;
            Vector3 centerWorld = t.TransformPoint(sphere.center);
            Vector3 localOffset = t.InverseTransformPoint(point) - sphere.center;
            Vector3 dirLocal = localOffset.sqrMagnitude > 1e-10f ? localOffset.normalized : Vector3.up;
            Vector3 surfaceWorld = t.TransformPoint(sphere.center + dirLocal * sphere.radius);
            Vector3 normalWorld = surfaceWorld - centerWorld;
            normalWorld = normalWorld.sqrMagnitude > 1e-10f ? normalWorld.normalized : Vector3.up;
            point = surfaceWorld + normalWorld * radius;
            return;
        }

        if (col is CapsuleCollider capsule)
        {
            Transform t = capsule.transform;
            Vector3 localPoint = t.InverseTransformPoint(point);
            Vector3 localOffset = localPoint - capsule.center;
            Vector3 axis = capsule.direction == 0
                ? Vector3.right
                : (capsule.direction == 1 ? Vector3.up : Vector3.forward);

            float halfSegment = Mathf.Max(0f, capsule.height * 0.5f - capsule.radius);
            float projected = Mathf.Clamp(Vector3.Dot(localOffset, axis), -halfSegment, halfSegment);
            Vector3 spineLocal = capsule.center + axis * projected;
            Vector3 radialLocal = localPoint - spineLocal;

            if (radialLocal.sqrMagnitude < 1e-10f)
            {
                Vector3 fallback = Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right;
                radialLocal = Vector3.ProjectOnPlane(fallback, axis).normalized;
            }
            else
            {
                radialLocal.Normalize();
            }

            Vector3 spineWorld = t.TransformPoint(spineLocal);
            Vector3 surfaceWorld = t.TransformPoint(spineLocal + radialLocal * capsule.radius);
            Vector3 normalWorld = surfaceWorld - spineWorld;
            normalWorld = normalWorld.sqrMagnitude > 1e-10f ? normalWorld.normalized : Vector3.up;
            point = surfaceWorld + normalWorld * radius;
            return;
        }

        Vector3 away = point - col.bounds.center;
        Vector3 dir = away.sqrMagnitude > 1e-10f ? away.normalized : Vector3.up;
        Vector3 outsideProbe = col.bounds.center + dir * (col.bounds.extents.magnitude + radius + 1f);
        point = col.ClosestPoint(outsideProbe) + dir * radius;
    }

    private void ApplyBoneTransforms()
    {
        int count = _bones.Length;
        for (int i = 0; i < count - 1; i++)
        {
            _bones[i].position = _positions[i];

            Vector3 targetDir = _positions[i + 1] - _positions[i];
            if (targetDir.sqrMagnitude > 1e-10f)
            {
                Vector3 currentDir = _bones[i].TransformDirection(_localAxes[i]);
                if (currentDir.sqrMagnitude > 1e-10f)
                {
                    Quaternion delta = Quaternion.FromToRotation(currentDir, targetDir.normalized);
                    _bones[i].rotation = delta * _bones[i].rotation;
                }
            }
        }

        _bones[count - 1].position = _positions[count - 1];
    }
}
