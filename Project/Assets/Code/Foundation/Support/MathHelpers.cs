using UnityEngine;
using UnityEngine.Animations;
namespace Resonance.Foundation
{

    public static class MathHelpers
    {
        public static Vector3 Gravity => Physics.gravity;
        public static float InverseLerp(Vector3 a, Vector3 b, Vector3 value)
        {
            Vector3 AB = b - a;
            Vector3 AV = value - a;
            return Vector3.Dot(AV, AB) / Vector3.Dot(AB, AB);
        }

        public static Quaternion ClampRotationAroundAxis(Quaternion q, float minimum, float maximum, Axis axis)
        {
            q.x /= q.w;
            q.y /= q.w;
            q.z /= q.w;
            q.w = 1.0f;

            float angle = 0;
            if (axis == Axis.X)
            {
                angle = 2.0f * Mathf.Rad2Deg * Mathf.Atan(q.x);
                angle = Mathf.Clamp(angle, minimum, maximum);
                q.x = Mathf.Tan(0.5f * Mathf.Deg2Rad * angle);
            }
            else
            {
                angle = 2.0f * Mathf.Rad2Deg * Mathf.Atan(q.y);
                angle = Mathf.Clamp(angle, minimum, maximum);
                q.y = Mathf.Tan(0.5f * Mathf.Deg2Rad * angle);
            }

            return q;
        }

        public static float Distance(Vector3 from, Vector3 to)
        {
            Vector3 v = new Vector3(from.x - to.x, from.y - to.y, from.z - to.z);
            return Mathf.Sqrt((v.x * v.x + v.y * v.y + v.z * v.z));
        }
        public static float Clamp360Angle(float angle, float min, float max)
        {
            if (angle <= min)
            {
                if (min > max)
                {
                    if (angle > max)
                    {
                        angle = GetNearestBetweenTwo(angle, min, max);
                    }
                }
                else
                {
                    angle = min;
                }
            }
            if (angle >= max)
            {
                if (min > max)
                {
                    if (angle < min)
                    {
                        angle = GetNearestBetweenTwo(angle, min, max);
                    }
                }
                else
                {
                    angle = max;
                }
            }
            return angle;
        }
        public static float GetNearestBetweenTwo(float val, float min, float max)
        {
            float v1 = min - val;
            float v2 = max - val;
            if (Mathf.Abs(v1) < Mathf.Abs(v2)) return min;
            return max;
        }
        public static float ClampAngle(float ang, float min, float max)
        {
            if (ang < -360f)
            {
                ang += 360f;
            }
            if (ang > 360f)
            {
                ang -= 360f;
            }
            return Mathf.Clamp(ang, min, max);
        }

        public static float WrapAngle(float angle)
        {
            angle %= 360;
            if (angle > 180)
                return angle - 360;

            return angle;
        }
        public static float AngleAroundAxis(Vector3 dirA, Vector3 dirB, Vector3 axis)
        {
            dirA = dirA - Vector3.Project(dirA, axis);
            dirB = dirB - Vector3.Project(dirB, axis);
            float angle = Vector3.Angle(dirA, dirB);
            return angle * (Vector3.Dot(axis, Vector3.Cross(dirA, dirB)) < 0 ? -1 : 1);
        }

        public static float AngleSigned(Vector3 vector1, Vector3 vector2, Vector3 normal)
        {
            return Mathf.Atan2(Vector3.Dot(normal, Vector3.Cross(vector1, vector2)), Vector3.Dot(vector1, vector2)) * Mathf.Rad2Deg;
        }

        public static bool Approximately(float a, float b, float tolerance = 1E-06f)
        {
            return Mathf.Abs(a - b) < tolerance;
        }
    	public static float LookAtAngle(Vector3 fromPosition, Vector3 fromForward, Vector3 toPosition)
        {
            return (Vector3.Cross(fromForward, (toPosition - fromPosition).normalized).y < 0.0f) ?
                    -Vector3.Angle(fromForward, (toPosition - fromPosition).normalized) :
                    Vector3.Angle(fromForward, (toPosition - fromPosition).normalized);
        }
        public static float LookAtAngleHorizontal(Vector3 fromPosition, Vector3 fromForward, Vector3 toPosition)
        {
            return LookAtAngle(
                HorizontalVector(fromPosition),
                HorizontalVector(fromForward),
                HorizontalVector(toPosition));
        }
    	public static Vector3 HorizontalVector(Vector3 value)
        {
            value.y = 0.0f;
            return value;
        }
        public static Vector3 CalculateDrag(Vector3 velocityVec)
        {
            float m = 0.2f;
            float C_d = 0.5f;
            float A = Mathf.PI * 0.05f * 0.05f;
            float rho = 1.225f;

            float k = 0.5f * C_d * rho * A;

            float vSqr = velocityVec.sqrMagnitude;

            float aDrag = (k * vSqr) / m;
            Vector3 dragVec = aDrag * velocityVec.normalized * -1f;

            return dragVec;
        }
        public static float Spring(float from, float to, float time)
        {
            time = Mathf.Clamp01(time);
            time = (Mathf.Sin(time * Mathf.PI * (.2f + 2.5f * time * time * time)) * Mathf.Pow(1f - time, 2.2f) + time) * (1f + (1.2f * (1f - time)));
            return from + (to - from) * time;
        }
        public static Vector3 Spring(Vector3 from, Vector3 to, float time)
        {
            return new Vector3(Spring(from.x, to.x, time), Spring(from.y, to.y, time), Spring(from.z, to.z, time));
        }
    }
}
