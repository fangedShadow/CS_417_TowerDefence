using System.Collections.Generic;
using UnityEngine;

namespace TowerDefence.AirForce
{
    // A predefined, editable flight path. Child transforms are the waypoints, in sibling order.
    // The path is smoothed into a Catmull-Rom curve and flattened onto the shared sky height.
    public sealed class AirFlightRoute : MonoBehaviour
    {
        public Color GizmoColor = new Color(1f, .35f, .2f);
        [Range(2, 24)] public int SamplesPerSegment = 10;

        private readonly List<Vector3> samples = new List<Vector3>();
        private readonly List<float> distances = new List<float>();
        public float Length { get; private set; }
        public IReadOnlyList<Vector3> Samples => samples;
        public bool Built => samples.Count > 1;

        public void Build(float altitude)
        {
            samples.Clear(); distances.Clear(); Length = 0;
            var points = new List<Vector3>();
            foreach (Transform child in transform)
            {
                var p = child.position; p.y = altitude; points.Add(p);
            }
            if (points.Count < 2) return;
            for (int i = 0; i < points.Count - 1; i++)
            {
                Vector3 p0 = points[Mathf.Max(0, i - 1)], p1 = points[i], p2 = points[i + 1], p3 = points[Mathf.Min(points.Count - 1, i + 2)];
                for (int s = 0; s < SamplesPerSegment; s++)
                    samples.Add(CatmullRom(p0, p1, p2, p3, s / (float)SamplesPerSegment));
            }
            samples.Add(points[points.Count - 1]);
            distances.Add(0);
            for (int i = 1; i < samples.Count; i++)
            {
                Length += Vector3.Distance(samples[i - 1], samples[i]);
                distances.Add(Length);
            }
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return .5f * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3);
        }

        public Vector3 Evaluate(float distance, out Vector3 tangent)
        {
            tangent = Vector3.forward;
            if (samples.Count == 0) return transform.position;
            if (samples.Count == 1) return samples[0];
            distance = Mathf.Clamp(distance, 0, Length);
            int low = 0, high = distances.Count - 1;
            while (high - low > 1)
            {
                int mid = (low + high) / 2;
                if (distances[mid] <= distance) low = mid; else high = mid;
            }
            float span = Mathf.Max(.0001f, distances[high] - distances[low]);
            tangent = (samples[high] - samples[low]).normalized;
            return Vector3.Lerp(samples[low], samples[high], (distance - distances[low]) / span);
        }

        // Horizontal distance from a point to the curve, used to keep flight lanes clear.
        public float HorizontalDistance(Vector3 point)
        {
            float best = float.MaxValue;
            var p = new Vector2(point.x, point.z);
            for (int i = 1; i < samples.Count; i++)
            {
                var a = new Vector2(samples[i - 1].x, samples[i - 1].z);
                var b = new Vector2(samples[i].x, samples[i].z);
                var ab = b - a;
                float t = ab.sqrMagnitude < .0001f ? 0 : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = GizmoColor;
            Transform previous = null;
            foreach (Transform child in transform)
            {
                Gizmos.DrawWireSphere(child.position, .6f);
                if (previous != null) Gizmos.DrawLine(previous.position, child.position);
                previous = child;
            }
        }
    }
}
