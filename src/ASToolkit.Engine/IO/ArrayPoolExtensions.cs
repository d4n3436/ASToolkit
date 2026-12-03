using System.Buffers;

namespace ASToolkit.Engine.IO;

// port-only
internal static class ArrayPoolExtensions
{
    extension<T>(ArrayPool<T> pool)
    {
        public T[] RentAndClear(int length)
        {
            var array = pool.Rent(length);
            array.AsSpan(0, length).Clear();
            return array;
        }
    }
}
