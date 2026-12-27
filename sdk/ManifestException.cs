using System;

namespace EAVFW.Extensions.Manifest.SDK
{
    /// <summary>
    /// Something in the manifest is not right. The message is for the one who wrote it, and says where.
    /// </summary>
    public class ManifestException : Exception
    {
        public ManifestException(string message) : base(message)
        {
        }
    }
}
