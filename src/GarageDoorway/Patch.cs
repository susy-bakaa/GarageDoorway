// Copyright (C) 2026 susy_baka
// Licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. See LICENSE.

using System.IO;
using UnityEngine;

namespace GarageDoorway
{
    internal abstract class Patch
    {
        private const float TransformTolerance = 0.001f;

        public abstract void Apply();
        public abstract void Restore();

        protected static float[] ReadMatrix(BinaryReader reader)
        {
            float[] values = new float[12];
            for (int i = 0; i < values.Length; i++)
                values[i] = reader.ReadSingle();
            return values;
        }

        protected static bool MatchesMatrix(Transform target, float[] values)
        {
            Matrix4x4 matrix = target.localToWorldMatrix;
            for (int row = 0; row < 3; row++)
                for (int column = 0; column < 4; column++)
                {
                    float difference = Mathf.Abs(matrix[row, column] - values[row * 4 + column]);
                    if (float.IsNaN(difference) || difference > TransformTolerance)
                        return false;
                }
            return true;
        }

        protected static Vector3 ReadVector3(BinaryReader reader)
        {
            return new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        }
    }
}
