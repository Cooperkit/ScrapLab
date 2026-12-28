using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RaidRescue
{
    internal sealed class PhysicalCreationBodyRecord
    {
        internal long Id;
        internal int WorldId;
        internal bool Dynamic;
        internal PositionInfo Position;
        internal QuaternionInfo Rotation;
        internal bool TransformValid;
        internal string TransformError;
        internal string CreationKey;
        internal List<long> Shapes = new List<long>();
    }

    internal sealed class PhysicalCreationShapeRecord
    {
        internal long Id;
        internal long BodyId;
        internal byte Type;
        internal string Uuid;
        internal long Quantity;
        internal PositionInfo LocalGridPosition;
        internal QuaternionInfo LocalRotation;
        internal int SizeX;
        internal int SizeY;
        internal int SizeZ;
        internal byte OrientationToken;
        internal string Color;
        internal bool TransformValid;
        internal string TransformError;
    }

    internal sealed class PhysicalCreationJointRecord
    {
        internal long Id, ShapeA, ShapeB;
        internal string Uuid, Color, TransformError;
        internal PositionInfo AnchorA, AnchorB;
        internal QuaternionInfo RotationA, RotationB;
        internal bool TransformValid, EndpointBValid;
    }

    internal static class PhysicalCreationTransforms
    {
        internal const byte BodyRecordTag = 0;
        internal const byte ShapeRecordTag = 1;
        internal const byte WeldedBody = 1;
        internal const byte MovingBody = 2;
        internal const byte ShapeBlock = 0x1f;
        internal const byte ShapePart = 0x20;
        internal const byte ShapeWedge = 0x28;
        internal const double BlockMeters = 0.25;

        internal static bool TryDecodeBody(byte[] data,
            out bool dynamic, out PositionInfo position,
            out QuaternionInfo rotation, out string error)
        {
            dynamic = false;
            position = new PositionInfo();
            rotation = Identity();
            error = String.Empty;
            if (data == null || data.Length < 55)
            {
                error = "RigidBody record is shorter than 55 bytes.";
                return false;
            }
            if (data[0] != BodyRecordTag)
            {
                error = "RigidBody record has an unknown leading tag.";
                return false;
            }
            if (data[1] != WeldedBody && data[1] != MovingBody)
            {
                error = "RigidBody record has an unknown physical-state tag.";
                return false;
            }
            dynamic = data[1] == MovingBody;
            position = new PositionInfo
            {
                X = ReadBigFloat(data, 43),
                Y = ReadBigFloat(data, 47),
                Z = ReadBigFloat(data, 51)
            };
            double a = ReadBigFloat(data, 27);
            double b = ReadBigFloat(data, 31);
            double c = ReadBigFloat(data, 35);
            double d = ReadBigFloat(data, 39);
            QuaternionInfo serialized = dynamic
                ? new QuaternionInfo { X = a, Y = b, Z = c, W = d }
                : new QuaternionInfo { W = a, Z = b, Y = c, X = d };
            if (!Finite(position) || !ValidQuaternion(serialized))
            {
                error = "RigidBody transform contains a non-finite value or zero quaternion.";
                return false;
            }
            rotation = Normalize(serialized);
            return true;
        }

        internal static PhysicalCreationShapeRecord DecodeShape(
            long id, long bodyId, byte[] data)
        {
            PhysicalCreationShapeRecord result =
                new PhysicalCreationShapeRecord
                {
                    Id = id,
                    BodyId = bodyId,
                    Type = data != null && data.Length > 1 ? data[1] : (byte)0,
                    Uuid = ReadUuid(data, 11),
                    Quantity = 1,
                    LocalGridPosition = new PositionInfo(),
                    LocalRotation = Identity(),
                    SizeX = 1,
                    SizeY = 1,
                    SizeZ = 1,
                    Color = String.Empty,
                    TransformError = String.Empty
                };
            if (data == null || data.Length < 42)
            {
                result.TransformError =
                    "ChildShape record is shorter than 42 bytes.";
                return result;
            }
            if (data[0] != ShapeRecordTag)
            {
                result.TransformError =
                    "ChildShape record has an unknown leading tag.";
                return result;
            }
            if (result.Type != ShapeBlock && result.Type != ShapePart &&
                result.Type != ShapeWedge)
            {
                result.TransformError = "ChildShape type " +
                    result.Type.ToString(CultureInfo.InvariantCulture) +
                    " is not supported by the physical renderer.";
                return result;
            }
            result.LocalGridPosition = new PositionInfo
            {
                X = ReadBigInt16(data, 31),
                Y = ReadBigInt16(data, 33),
                Z = ReadBigInt16(data, 35)
            };
            // The save stores paint as blue, green, red.
            result.Color = "#" + data[40].ToString("x2",
                CultureInfo.InvariantCulture) + data[39].ToString("x2",
                CultureInfo.InvariantCulture) + data[38].ToString("x2",
                CultureInfo.InvariantCulture);
            if (result.Type == ShapeBlock || result.Type == ShapeWedge)
            {
                if (data.Length < 47)
                {
                    result.TransformError =
                        "Compressed block/wedge dimensions are incomplete.";
                    return result;
                }
                result.SizeX = ReadBigInt16(data, 41);
                result.SizeY = ReadBigInt16(data, 43);
                result.SizeZ = ReadBigInt16(data, 45);
                if (result.SizeX <= 0 || result.SizeY <= 0 ||
                    result.SizeZ <= 0)
                {
                    result.TransformError =
                        "Compressed block/wedge dimensions are not positive.";
                    return result;
                }
                result.Quantity = checked((long)result.SizeX *
                    result.SizeY * result.SizeZ);
            }
            result.OrientationToken = result.Type == ShapePart
                ? data[41]
                : result.Type == ShapeWedge && data.Length > 47
                    ? data[47]
                    : (byte)0;
            string orientationError;
            if (!TryQuaternionFromToken(result.OrientationToken,
                out result.LocalRotation, out orientationError))
            {
                result.TransformError = orientationError;
                return result;
            }
            result.TransformValid = true;
            return result;
        }

        internal static PhysicalCreationJointRecord DecodeJoint(long id,
            long shapeA, long shapeB, byte[] data)
        {
            PhysicalCreationJointRecord result = new PhysicalCreationJointRecord
            {
                Id = id, ShapeA = shapeA, ShapeB = shapeB,
                Uuid = ReadUuid(data, 15), Color = String.Empty,
                TransformError = String.Empty
            };
            if (data == null || data.Length < 69 || data[0] != 2)
            {
                result.TransformError = "Joint record has an unsupported header or truncated transform.";
                return result;
            }
            // Joint grid vectors are serialized Z,Y,X (unlike ChildShape's
            // compact 16-bit X,Y,Z). Swapping these moves joints off their bodies.
            result.AnchorA = new PositionInfo { Z = ReadBigInt32(data, 39),
                Y = ReadBigInt32(data, 43), X = ReadBigInt32(data, 47) };
            result.AnchorB = new PositionInfo { Z = ReadBigInt32(data, 51),
                Y = ReadBigInt32(data, 55), X = ReadBigInt32(data, 59) };
            // Each byte pairs the same axis of A and B, rather than a
            // complete orientation. Low nibbles belong to A, high to B.
            byte a = (byte)((data[63] & 15) * 16 + (data[64] & 15));
            byte b = (byte)((data[63] & 240) + (data[64] >> 4));
            string error;
            result.TransformValid = TryQuaternionFromToken(a,
                out result.RotationA, out error);
            result.TransformError = error;
            result.EndpointBValid = TryQuaternionFromToken(b,
                out result.RotationB, out error);
            result.Color = "#" + data[68].ToString("x2") +
                data[67].ToString("x2") + data[66].ToString("x2");
            return result;
        }

        private static int ReadBigInt32(byte[] data, int offset)
        {
            return unchecked((data[offset] << 24) | (data[offset + 1] << 16) |
                (data[offset + 2] << 8) | data[offset + 3]);
        }

        internal static bool TryQuaternionFromToken(byte token,
            out QuaternionInfo rotation, out string error)
        {
            rotation = Identity();
            error = String.Empty;
            if (token == 0) return true;
            int xaxis = (token & 15) - 4;
            int zaxis = (token >> 4) - 4;
            double[] x = Axis(xaxis);
            double[] z = Axis(zaxis);
            if (x == null || z == null || Math.Abs(Dot(x, z)) > 0.001)
            {
                error = "ChildShape orientation token 0x" +
                    token.ToString("x2", CultureInfo.InvariantCulture) +
                    " does not contain two orthogonal signed axes.";
                return false;
            }
            double[] y = Cross(z, x);
            rotation = QuaternionFromColumns(x, y, z);
            return Finite(rotation);
        }

        internal static PositionInfo ComposeJointCenter(PositionInfo bodyPosition,
            QuaternionInfo bodyRotation, PositionInfo anchorCell,
            QuaternionInfo jointRotation, PositionInfo bounds)
        {
            // Joint anchors name the minimum corner of a grid CELL, unlike
            // ChildShape's oriented shape origin. Move to the rotated unit
            // cell's origin before adding the joint's own half-extents.
            // This is one cell on each reversed axis, independent of size.
            PositionInfo diagonal = Rotate(jointRotation,
                new PositionInfo { X = 1, Y = 1, Z = 1 });
            PositionInfo origin = new PositionInfo
            {
                X = anchorCell.X + (1 - diagonal.X) * .5,
                Y = anchorCell.Y + (1 - diagonal.Y) * .5,
                Z = anchorCell.Z + (1 - diagonal.Z) * .5
            };
            return ComposeCenter(bodyPosition, bodyRotation, origin,
                jointRotation, bounds);
        }

        internal static PositionInfo ComposeCenter(PositionInfo bodyPosition,
            QuaternionInfo bodyRotation, PositionInfo localGridPosition,
            QuaternionInfo localRotation, PositionInfo bounds)
        {
            PositionInfo half = new PositionInfo
            {
                X = bounds.X * .5,
                Y = bounds.Y * .5,
                Z = bounds.Z * .5
            };
            PositionInfo orientedHalf = Rotate(localRotation, half);
            PositionInfo localCenter = new PositionInfo
            {
                X = localGridPosition.X * BlockMeters + orientedHalf.X,
                Y = localGridPosition.Y * BlockMeters + orientedHalf.Y,
                Z = localGridPosition.Z * BlockMeters + orientedHalf.Z
            };
            PositionInfo worldOffset = Rotate(bodyRotation, localCenter);
            return new PositionInfo
            {
                X = bodyPosition.X + worldOffset.X,
                Y = bodyPosition.Y + worldOffset.Y,
                Z = bodyPosition.Z + worldOffset.Z
            };
        }

        internal static QuaternionInfo Multiply(QuaternionInfo left,
            QuaternionInfo right)
        {
            return Normalize(new QuaternionInfo
            {
                X = left.W * right.X + left.X * right.W +
                    left.Y * right.Z - left.Z * right.Y,
                Y = left.W * right.Y - left.X * right.Z +
                    left.Y * right.W + left.Z * right.X,
                Z = left.W * right.Z + left.X * right.Y -
                    left.Y * right.X + left.Z * right.W,
                W = left.W * right.W - left.X * right.X -
                    left.Y * right.Y - left.Z * right.Z
            });
        }

        internal static PositionInfo Rotate(QuaternionInfo rotation,
            PositionInfo value)
        {
            QuaternionInfo q = Normalize(rotation);
            double tx = 2 * (q.Y * value.Z - q.Z * value.Y);
            double ty = 2 * (q.Z * value.X - q.X * value.Z);
            double tz = 2 * (q.X * value.Y - q.Y * value.X);
            return new PositionInfo
            {
                X = value.X + q.W * tx + q.Y * tz - q.Z * ty,
                Y = value.Y + q.W * ty + q.Z * tx - q.X * tz,
                Z = value.Z + q.W * tz + q.X * ty - q.Y * tx
            };
        }

        internal static QuaternionInfo Normalize(QuaternionInfo value)
        {
            if (value == null) return Identity();
            double length = Math.Sqrt(value.X * value.X + value.Y * value.Y +
                value.Z * value.Z + value.W * value.W);
            if (!Finite(length) || length < .0000001) return Identity();
            return new QuaternionInfo
            {
                X = value.X / length,
                Y = value.Y / length,
                Z = value.Z / length,
                W = value.W / length
            };
        }

        internal static bool QuaternionEquivalent(QuaternionInfo left,
            QuaternionInfo right, double tolerance)
        {
            left = Normalize(left);
            right = Normalize(right);
            double dot = Math.Abs(left.X * right.X + left.Y * right.Y +
                left.Z * right.Z + left.W * right.W);
            return Math.Abs(1 - dot) <= tolerance;
        }

        private static QuaternionInfo QuaternionFromColumns(double[] x,
            double[] y, double[] z)
        {
            double m00 = x[0], m01 = y[0], m02 = z[0];
            double m10 = x[1], m11 = y[1], m12 = z[1];
            double m20 = x[2], m21 = y[2], m22 = z[2];
            double trace = m00 + m11 + m22;
            QuaternionInfo q = new QuaternionInfo();
            if (trace > 0)
            {
                double s = Math.Sqrt(trace + 1.0) * 2;
                q.W = .25 * s;
                q.X = (m21 - m12) / s;
                q.Y = (m02 - m20) / s;
                q.Z = (m10 - m01) / s;
            }
            else if (m00 > m11 && m00 > m22)
            {
                double s = Math.Sqrt(1.0 + m00 - m11 - m22) * 2;
                q.W = (m21 - m12) / s;
                q.X = .25 * s;
                q.Y = (m01 + m10) / s;
                q.Z = (m02 + m20) / s;
            }
            else if (m11 > m22)
            {
                double s = Math.Sqrt(1.0 + m11 - m00 - m22) * 2;
                q.W = (m02 - m20) / s;
                q.X = (m01 + m10) / s;
                q.Y = .25 * s;
                q.Z = (m12 + m21) / s;
            }
            else
            {
                double s = Math.Sqrt(1.0 + m22 - m00 - m11) * 2;
                q.W = (m10 - m01) / s;
                q.X = (m02 + m20) / s;
                q.Y = (m12 + m21) / s;
                q.Z = .25 * s;
            }
            return Normalize(q);
        }

        private static double[] Axis(int value)
        {
            double sign = value < 0 ? -1 : 1;
            switch (Math.Abs(value))
            {
                case 1: return new[] { sign, 0.0, 0.0 };
                case 2: return new[] { 0.0, sign, 0.0 };
                case 3: return new[] { 0.0, 0.0, sign };
                default: return null;
            }
        }

        private static double Dot(double[] a, double[] b)
        { return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]; }

        private static double[] Cross(double[] a, double[] b)
        {
            return new[]
            {
                a[1] * b[2] - a[2] * b[1],
                a[2] * b[0] - a[0] * b[2],
                a[0] * b[1] - a[1] * b[0]
            };
        }

        private static short ReadBigInt16(byte[] data, int offset)
        {
            return unchecked((short)((data[offset] << 8) |
                data[offset + 1]));
        }

        private static float ReadBigFloat(byte[] data, int offset)
        {
            byte[] value = new byte[4];
            value[0] = data[offset + 3];
            value[1] = data[offset + 2];
            value[2] = data[offset + 1];
            value[3] = data[offset];
            return BitConverter.ToSingle(value, 0);
        }

        private static string ReadUuid(byte[] data, int offset)
        {
            if (data == null || offset < 0 || offset + 16 > data.Length)
                return String.Empty;
            StringBuilder hex = new StringBuilder(32);
            for (int index = 15; index >= 0; index--)
                hex.Append(data[offset + index].ToString("x2",
                    CultureInfo.InvariantCulture));
            string value = hex.ToString();
            return value.Substring(0, 8) + "-" + value.Substring(8, 4) + "-" +
                value.Substring(12, 4) + "-" + value.Substring(16, 4) + "-" +
                value.Substring(20, 12);
        }

        private static QuaternionInfo Identity()
        { return new QuaternionInfo { W = 1 }; }

        private static bool Finite(PositionInfo value)
        {
            return value != null && Finite(value.X) && Finite(value.Y) &&
                Finite(value.Z);
        }

        private static bool Finite(QuaternionInfo value)
        {
            return value != null && Finite(value.X) && Finite(value.Y) &&
                Finite(value.Z) && Finite(value.W);
        }

        private static bool Finite(double value)
        { return !Double.IsNaN(value) && !Double.IsInfinity(value); }

        private static bool ValidQuaternion(QuaternionInfo value)
        {
            if (!Finite(value)) return false;
            double lengthSquared = value.X * value.X + value.Y * value.Y +
                value.Z * value.Z + value.W * value.W;
            return Finite(lengthSquared) && lengthSquared >= .000000000001;
        }
    }
}
