using System;
using System.IO;
using System.Reflection;
using System.Xml;

namespace NoteFeatureSupport
{
    internal static class ShlEmbeddedResource
    {
        internal const string FileName = "SHL_1.svg";
        internal const string ResourceName = "NoteFeatureSupport.SHL_1.svg";

        private static readonly object Sync = new object();
        private static int availabilityState;
        private static string availabilityError = string.Empty;

        internal static bool Exists(string dataPath)
        {
            if (!IsShlPath(dataPath))
                return LCPackage.Manager.FileExist(dataPath, SearchOption.TopDirectoryOnly);

            string error;
            return EnsureAvailable(out error);
        }

        internal static void Load(XmlDocument document, string dataPath)
        {
            if (!IsShlPath(dataPath))
            {
                using (var stream = LCPackage.Manager.OpenRead(dataPath))
                    document.Load(stream);
                return;
            }

            string error;
            if (!EnsureAvailable(out error))
                throw new InvalidDataException(error);

            using (var stream = OpenResourceStream())
            {
                if (stream == null)
                    throw new FileNotFoundException("embedded SHL resource is missing", ResourceName);
                document.Load(stream);
            }
        }

        internal static bool EnsureAvailable(out string error)
        {
            lock (Sync)
            {
                if (availabilityState == 0)
                    ValidateResource();

                error = availabilityError;
                return availabilityState == 1;
            }
        }

        private static void ValidateResource()
        {
            try
            {
                using (var stream = OpenResourceStream())
                {
                    if (stream == null)
                        throw new FileNotFoundException("embedded SHL resource is missing", ResourceName);
                    if (!stream.CanRead || stream.Length == 0)
                        throw new InvalidDataException("embedded SHL resource is empty");

                    var document = new XmlDocument
                    {
                        XmlResolver = null
                    };
                    document.Load(stream);

                    var polylines = document.GetElementsByTagName("polyline");
                    if (polylines.Count != 1 || !(polylines[0] is XmlElement polyline))
                        throw new InvalidDataException("embedded SHL resource must contain exactly one polyline");

                    var points = polyline.GetAttribute("points");
                    var pointTokens = points.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                    if (pointTokens.Length != 3)
                        throw new InvalidDataException("embedded SHL polyline must contain exactly three points");
                }

                availabilityError = string.Empty;
                availabilityState = 1;
            }
            catch (Exception exception)
            {
                availabilityError = "SHL embedded resource validation failed: " + exception.Message;
                availabilityState = -1;
            }
        }

        private static Stream OpenResourceStream()
        {
            return typeof(ShlEmbeddedResource).Assembly.GetManifestResourceStream(ResourceName);
        }

        private static bool IsShlPath(string dataPath)
        {
            if (string.IsNullOrEmpty(dataPath))
                return false;

            try
            {
                return string.Equals(Path.GetFileName(dataPath), FileName, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }
    }
}
