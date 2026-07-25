using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Manager;

namespace NoteFeatureSupport
{
    internal static class ShlSlideManagerSupport
    {
        private const int OriginalSlideTypeCount = 14;

        private static readonly object StatusSync = new object();
        private static bool registrationAttempted;
        private static bool registrationSucceeded;
        private static string registrationError = string.Empty;

        internal static void Register(SlideManager manager)
        {
            if (manager == null)
                return;

            IList slideDataList = null;
            IList hitAreaList = null;
            var slideCountBefore = -1;
            var hitCountBefore = -1;

            try
            {
                string resourceError;
                var resourceAvailable = ShlEmbeddedResource.EnsureAvailable(out resourceError);
                if (!resourceAvailable)
                {
                    PatchLog.ErrorOnce(
                        "shl-resource-unavailable",
                        "[SHL] disabled: " + resourceError);
                }

                var managerType = typeof(SlideManager);
                var slideDataField = managerType.GetField("_slideDataList", BindingFlags.Instance | BindingFlags.NonPublic);
                var hitAreaField = managerType.GetField("_hitAreaList", BindingFlags.Instance | BindingFlags.NonPublic);
                var dataParamType = managerType.GetNestedType("DataParam", BindingFlags.NonPublic);
                var addHitArea = FindMethod(managerType, "AddHitArea", 2);
                var dataParamConstructor = FindConstructor(dataParamType, 3);

                if (slideDataField == null || hitAreaField == null || dataParamType == null
                    || addHitArea == null || dataParamConstructor == null)
                {
                    throw new MissingMemberException("SlideManager SHL registration anchors are missing");
                }

                slideDataList = slideDataField.GetValue(manager) as IList;
                hitAreaList = hitAreaField.GetValue(manager) as IList;
                if (slideDataList == null || hitAreaList == null)
                    throw new InvalidOperationException("SlideManager registration lists are unavailable");

                slideCountBefore = slideDataList.Count;
                hitCountBefore = hitAreaList.Count;
                if (slideCountBefore != OriginalSlideTypeCount || hitCountBefore != OriginalSlideTypeCount)
                {
                    throw new InvalidOperationException(
                        $"unexpected SlideManager list sizes: paths={slideCountBefore}, hitAreas={hitCountBefore}");
                }

                var dataPaths = CreateDataPaths(resourceAvailable);
                var dataParam = dataParamConstructor.Invoke(new object[] { dataPaths, false, false });
                slideDataList.Add(dataParam);
                addHitArea.Invoke(manager, new object[] { CreateHitAreas(), false });

                if (slideDataList.Count != OriginalSlideTypeCount + 1
                    || hitAreaList.Count != OriginalSlideTypeCount + 1)
                {
                    throw new InvalidOperationException("SlideManager did not append the SHL slots");
                }

                SetRegistrationStatus(true, string.Empty);
            }
            catch (Exception exception)
            {
                RollBack(slideDataList, slideCountBefore);
                RollBack(hitAreaList, hitCountBefore);

                var root = exception is TargetInvocationException invocation && invocation.InnerException != null
                    ? invocation.InnerException
                    : exception;
                var message = "SHL SlideManager registration failed: " + root.Message;
                SetRegistrationStatus(false, message);
                PatchLog.ErrorOnce("shl-registration-failed", "[SHL] disabled: " + message);
            }
        }

        internal static bool EnsureReady(out string error)
        {
            string resourceError;
            if (!ShlEmbeddedResource.EnsureAvailable(out resourceError))
            {
                error = resourceError;
                return false;
            }

            lock (StatusSync)
            {
                if (registrationAttempted && !registrationSucceeded)
                {
                    error = registrationError;
                    return false;
                }
            }

            error = string.Empty;
            return true;
        }

        private static List<string> CreateDataPaths(bool resourceAvailable)
        {
            return new List<string>
            {
                resourceAvailable ? ShlEmbeddedResource.FileName : string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty
            };
        }

        private static List<List<SlideManager.HitArea>> CreateHitAreas()
        {
            return new List<List<SlideManager.HitArea>>
            {
                new List<SlideManager.HitArea>
                {
                    CreateHitArea(new[] { InputManager.TouchPanelArea.A1 }, 156.42124938964844, 43.27423858642578),
                    CreateHitArea(new[] { InputManager.TouchPanelArea.B1 }, 128.9917755126953, 42.19921875),
                    CreateHitArea(new[] { InputManager.TouchPanelArea.C1, InputManager.TouchPanelArea.C2 }, 218.6302947998047, 42.19921875),
                    CreateHitArea(new[] { InputManager.TouchPanelArea.B1 }, 128.9917755126953, 43.27423858642578),
                    CreateHitArea(new[] { InputManager.TouchPanelArea.A1 }, 156.42124938964844, 0.0)
                },
                new List<SlideManager.HitArea>(),
                new List<SlideManager.HitArea>(),
                new List<SlideManager.HitArea>(),
                new List<SlideManager.HitArea>(),
                new List<SlideManager.HitArea>(),
                new List<SlideManager.HitArea>(),
                new List<SlideManager.HitArea>()
            };
        }

        private static SlideManager.HitArea CreateHitArea(
            IEnumerable<InputManager.TouchPanelArea> hitPoints,
            double pushDistance,
            double releaseDistance)
        {
            return new SlideManager.HitArea
            {
                HitPoints = new List<InputManager.TouchPanelArea>(hitPoints),
                PushDistance = pushDistance,
                ReleaseDistance = releaseDistance
            };
        }

        private static MethodInfo FindMethod(System.Type type, string name, int parameterCount)
        {
            if (type == null)
                return null;

            var methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            for (var i = 0; i < methods.Length; i++)
            {
                if (methods[i].Name == name && methods[i].GetParameters().Length == parameterCount)
                    return methods[i];
            }

            return null;
        }

        private static ConstructorInfo FindConstructor(System.Type type, int parameterCount)
        {
            if (type == null)
                return null;

            var constructors = type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            for (var i = 0; i < constructors.Length; i++)
            {
                if (constructors[i].GetParameters().Length == parameterCount)
                    return constructors[i];
            }

            return null;
        }

        private static void RollBack(IList list, int expectedCount)
        {
            if (list == null || expectedCount < 0)
                return;

            while (list.Count > expectedCount)
                list.RemoveAt(list.Count - 1);
        }

        private static void SetRegistrationStatus(bool succeeded, string error)
        {
            lock (StatusSync)
            {
                registrationAttempted = true;
                registrationSucceeded = succeeded;
                registrationError = error ?? string.Empty;
            }
        }
    }
}
