using System;

namespace LastTrain.Config
{
    static class ConfigValidation
    {
        public static void EnsureLength(ref float[] values, int length)
        {
            if (values == null)
                values = new float[length];
            else if (values.Length != length)
                Array.Resize(ref values, length);
        }
    }
}
