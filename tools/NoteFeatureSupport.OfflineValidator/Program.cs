using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length < 3)
        {
            System.Console.Error.WriteLine("Usage: NoteFeatureSupport.OfflineValidator <target.dll> <output.dll> <patch1.mm.dll> [patch2.mm.dll ...]");
            return 1;
        }

        try
        {
            var target = Path.GetFullPath(args[0]);
            var output = Path.GetFullPath(args[1]);
            var patches = args.Skip(2).Select(Path.GetFullPath).ToArray();
            Directory.CreateDirectory(Path.GetDirectoryName(output));

            using (var modder = new MonoModder
            {
                InputPath = target,
                OutputPath = output,
                LogVerboseEnabled = false
            })
            {
                // IL 合并验证只关心目标程序集，不让旧版 Cecil/PDB writer 的局部变量范围阻断输出。
                modder.ReaderParameters.ReadSymbols = false;
                modder.WriterParameters.WriteSymbols = false;
                modder.Read();
                for (var i = 0; i < patches.Length; i++)
                    modder.ReadMod(patches[i]);

                AddDependencyDir(modder, Path.GetDirectoryName(target));
                AddDependencyDir(modder, Path.GetDirectoryName(output));
                for (var i = 0; i < patches.Length; i++)
                {
                    AddDependencyDir(modder, Path.GetDirectoryName(patches[i]));
                    AddSiblingCoreDir(modder, Path.GetDirectoryName(patches[i]));
                }
                AddSiblingCoreDir(modder, Path.GetDirectoryName(target));

                modder.MapDependencies();
                modder.AutoPatch();
                using (var stream = File.Create(output))
                    modder.Write(stream, output);
            }

            using (var module = ModuleDefinition.ReadModule(output))
                Validate(module);

            System.Console.WriteLine("NoteFeatureSupport.OfflineValidator: PASS");
            return 0;
        }
        catch (Exception exception)
        {
            System.Console.Error.WriteLine("NoteFeatureSupport.OfflineValidator: FAIL");
            PrintException(exception, string.Empty);
            return 2;
        }
    }

    private static void Validate(ModuleDefinition module)
    {
        Require(module.GetType("MonoMod.WasHere") != null, "MonoMod.WasHere is missing");
        Require(module.Types.All(type => !type.Name.StartsWith("patch_", StringComparison.Ordinal)), "patch_* type remains in output");
        var monoModReference = module.AssemblyReferences.FirstOrDefault(reference => reference.Name == "MonoMod");
        if (monoModReference != null)
            System.Console.WriteLine("[Validator] note: unused MonoMod AssemblyRef retained by Cecil; no Mine type/method references are emitted");

        RequireType(module, "NoteFeatureSupport.MineRuntime");
        RequireType(module, "NoteFeatureSupport.MineVisual");
        RequireType(module, "NoteFeatureSupport.PatchLog");
        var mineTailParser = RequireType(module, "NoteFeatureSupport.MineTailParser");
        var mineChartLoader = RequireType(module, "NoteFeatureSupport.MineChartLoader");
        Require(AnyMethodCalls(mineTailParser, "TryParse", "String", "Contains")
                && AnyMethodCalls(mineTailParser, "TryParse", "String", "Replace"),
            "MineTailParser does not use exact String.Contains/Replace marker handling");
        Require(AnyMethodCalls(mineChartLoader, "TryPrepare", "String", "Contains"),
            "MineChartLoader does not use String.Contains for Mine detection");

        var noteData = RequireType(module, "Manager.NoteData");
        Require(noteData.Fields.Any(field => field.Name == "isMine"), "NoteData.isMine is missing");
        Require(noteData.Fields.Any(field => field.Name == "mineRecordOrdinal"), "NoteData.mineRecordOrdinal is missing");
        Require(noteData.Fields.Any(field => field.Name == "mineRawTail"), "NoteData.mineRawTail is missing");

        var notesReader = RequireType(module, "Manager.NotesReader");
        var mineTailMap = notesReader.Fields.SingleOrDefault(field => field.Name == "mineTailMap");
        Require(mineTailMap != null, "NotesReader.mineTailMap is missing");
        var getMineTailMap = notesReader.Methods.SingleOrDefault(method => method.Name == "__MineGetTailMap");
        Require(getMineTailMap != null
                && Calls(getMineTailMap, "MineChartLoader", "CreateTailMap")
                && WritesField(getMineTailMap, "mineTailMap"),
            "NotesReader.__MineGetTailMap does not lazily initialize mineTailMap");
        Require(AnyMethodCalls(notesReader, "loadMa2Main", null, "__MineGetTailMap")
                && AnyMethodCalls(notesReader, "loadNote", null, "__MineGetTailMap"),
            "NotesReader Mine wrappers do not initialize mineTailMap before use");
        Require(!ReadsField(notesReader.Methods.Single(method => method.Name == "loadMa2Main"), "mineTailMap")
                && !ReadsField(notesReader.Methods.Single(method => method.Name == "loadNote"), "mineTailMap"),
            "NotesReader Mine wrappers still read mineTailMap directly");
        var applyTailInfo = notesReader.Methods.SingleOrDefault(method => method.Name == "__MineApplyTailInfo");
        Require(applyTailInfo != null
                && WritesField(applyTailInfo, "isMine")
                && WritesField(applyTailInfo, "mineRecordOrdinal")
                && WritesField(applyTailInfo, "mineRawTail")
                && AnyMethodCalls(notesReader, "loadNote", null, "__MineApplyTailInfo"),
            "loadNote does not overwrite all Mine metadata on every loaded note");
        Require(AnyMethodCalls(notesReader, "loadMa2Main", "MineChartLoader", "TryPrepare"), "loadMa2Main does not validate Mine tails");
        Require(AnyMethodCalls(notesReader, "loadMa2Main", "MineVisual", "EnsureAvailable"), "loadMa2Main does not validate Mine resources");
        Require(AnyMethodCalls(notesReader, "loadMa2Main", "MineChartLoader", "TryNormalizeSlideChains"), "loadMa2Main does not validate Slide chains");
        Require(AnyMethodCalls(notesReader, "calcEach", null, "orig_calcEach"), "calcEach wrapper does not call the original Each builder");
        Require(AnyMethodCalls(notesReader, "loadNote", null, "set_Item"), "loadNote does not sanitize the MA2 tail before original parsing");
        Require(AllMethods(notesReader).Any(method => Calls(method, null, "__SoflanLoadNote")), "Soflan loadNote hook is missing from the Mine patch chain");
        Require(AllMethods(notesReader).Any(method => Calls(method, null, "__SoflanClearAll")), "Soflan loadMa2Main clear hook is missing");
        Require(AllMethods(notesReader).Any(method => Calls(method, null, "__SoflanLoadComposition")), "Soflan composition hook is missing");

        var soflanMarkerParser = RequireType(module, "SoflanSupport.SoflanMarkerParser");
        Require(AnyMethodCalls(soflanMarkerParser, "TryParse", "Regex", "Matches"),
            "SoflanMarkerParser does not use Regex.Matches for mixed modifier fields");
        var soflanManager = RequireType(module, "SoflanSupport.SoflanManager");
        Require(AnyMethodCalls(soflanManager, "loadNote", "SoflanMarkerParser", "TryParse"),
            "SoflanManager.loadNote does not use the shared regex marker parser");
        Require(AnyMethodCalls(soflanManager, "FailSoflanMarker", "PatchLog", "Error"),
            "Soflan marker failures do not use the Release error log entry point");

        var gameManager = RequireType(module, "Manager.GameManager");
        var isAutoPlay = gameManager.Methods.First(method => method.Name == "IsAutoPlay" && method.Parameters.Count == 0);
        Require(Calls(isAutoPlay, "MineRuntime", "get_ForceMineManualPlay")
                && Calls(isAutoPlay, "MineRuntime", "get_ForceMineAutoPlay"),
            "GameManager.IsAutoPlay does not expose both Mine player and automatic channels");
        var autoJudge = gameManager.Methods.First(method => method.Name == "AutoJudge" && method.Parameters.Count == 0);
        Require(Calls(autoJudge, "MineRuntime", "get_ForceMineAutoPlay"),
            "GameManager.AutoJudge does not provide Mine-local Critical judgment");
        var getGameMsecAdd = gameManager.Methods.First(method => method.Name == "GetGameMSecAdd" && method.Parameters.Count == 0);
        var getGameMsecAddD = gameManager.Methods.First(method => method.Name == "GetGameMSecAddD" && method.Parameters.Count == 0);
        Require(Calls(getGameMsecAdd, "MineRuntime", "get_SuppressFrameAdvance")
                && Calls(getGameMsecAddD, "MineRuntime", "get_SuppressFrameAdvance"),
            "Mine player channel does not suppress duplicate frame-time accumulation");

        var gamePlayManager = RequireType(module, "Manager.GamePlayManager");
        Require(AnyMethodCalls(gamePlayManager, "Initialize", "MineRuntime", "ClearTransientState"),
            "GamePlayManager.Initialize does not clear Mine transient state");

        var gameScore = RequireType(module, "Manager.GameScoreList");
        Require(AnyMethodCalls(gameScore, "SetResult", "MineRuntime", "TryConvertResult"), "GameScoreList.SetResult does not apply Mine policy");
        Require(AnyMethodCalls(gameScore, "SetResult", "MineRuntime", "RecordResult"), "GameScoreList.SetResult does not record final outcomes");
        Require(AnyMethodCalls(gameScore, "FinishPlay", "MineRuntime", "EnterNaturalFinish"), "FinishPlay is not marked as a natural result source");

        var mineRuntime = RequireType(module, "NoteFeatureSupport.MineRuntime");
        Require(!AllMethods(mineRuntime).Any(method => Calls(method, "GameManager", "set_AutoPlay")), "MineRuntime still mutates global GameManager.AutoPlay");
        Require(!AllMethods(mineRuntime).Any(method => Calls(method, "GameManager", "set_SpecialAP")), "MineRuntime mutates global GameManager.SpecialAP");
        Require(AnyMethodCalls(mineRuntime, "TryConvertResult", "MinePolicyCore", "ResolveTiming"),
            "MineRuntime.TryConvertResult does not use the source-aware Mine result policy");
        var tryBeginLiveMiss = mineRuntime.Methods.First(method => method.Name == "TryBeginLiveMiss");
        Require(ReadsField(tryBeginLiveMiss, "PlayerTriggered")
                && ReadsField(tryBeginLiveMiss, "CompletionSource")
                && Calls(tryBeginLiveMiss, "MinePolicyCore", "ShouldEmitLiveMiss")
                && Calls(tryBeginLiveMiss, "MineRuntime", "PlayMissSound"),
            "Mine MISS audio is not restricted to player-owned live outcomes");
        Require(AllMethods(mineRuntime)
                .Where(method => Calls(method, "MineRuntime", "PlayMissSound"))
                .All(method => method.Name == "TryBeginLiveMiss"),
            "Mine MISS audio can be played outside TryBeginLiveMiss");
        var clearTransientState = mineRuntime.Methods.First(method => method.Name == "ClearTransientState");
        Require(WritesField(clearTransientState, "feedbackSuppressionDepth")
                && WritesField(clearTransientState, "noteCheckSource")
                && WritesField(clearTransientState, "frameAdvanceSuppressionDepth")
                && WritesField(clearTransientState, "resultSource")
                && WritesField(clearTransientState, "resultScore")
                && WritesField(clearTransientState, "resultIndex")
                && WritesField(clearTransientState, "resultRuntimeObject"),
            "MineRuntime.ClearTransientState does not reset the complete thread-local result context");

        var mineVisual = RequireType(module, "NoteFeatureSupport.MineVisual");
        var mineVisualResource = module.Resources
            .OfType<EmbeddedResource>()
            .SingleOrDefault(resource => resource.Name == "NoteFeatureSupport.NoteFeatureVisuals");
        Require(mineVisualResource != null, "embedded NoteFeatureSupport.NoteFeatureVisuals resource is missing");
        var mineVisualBytes = mineVisualResource.GetResourceData();
        Require(mineVisualBytes.Length >= 7
                && mineVisualBytes[0] == (byte)'U'
                && mineVisualBytes[1] == (byte)'n'
                && mineVisualBytes[2] == (byte)'i'
                && mineVisualBytes[3] == (byte)'t'
                && mineVisualBytes[4] == (byte)'y'
                && mineVisualBytes[5] == (byte)'F'
                && mineVisualBytes[6] == (byte)'S',
            "embedded Mine visual resource is not a UnityFS AssetBundle");
        Require(AnyMethodCalls(mineVisual, "ReadEmbeddedBundle", "Assembly", "GetManifestResourceStream"),
            "MineVisual does not read the embedded bundle from Assembly-CSharp");
        Require(AnyMethodCalls(mineVisual, "EnsureAvailable", "AssetBundle", "LoadFromMemory"),
            "MineVisual does not load the embedded AssetBundle from memory");
        Require(!AnyMethodCalls(mineVisual, "EnsureAvailable", "AssetBundle", "LoadFromFile"),
            "MineVisual still depends on an external AssetBundle file");
        Require(AnyMethodCalls(mineVisual, "Apply", null, "GetComponentsInChildren"), "MineVisual does not cache child renderers on first apply");
        Require(AnyMethodCalls(mineVisual, "Clear", null, "Restore"), "MineVisual does not restore cached renderer state");
        Require(AnyMethodCalls(mineVisual, "Apply", "GameObject", "SetActive")
                && AnyMethodCalls(mineVisual, "Restore", "GameObject", "SetActive"),
            "MineVisual does not suppress and restore the EX overlay active state");

        var slideRoot = RequireType(module, "Monitor.SlideRoot");
        Require(slideRoot.Fields.Count(field => field.Name == "_hitIndex") == 1
                && slideRoot.Fields.Count(field => field.Name == "_hitAreaList") == 1,
            "SlideRoot Mine shadow fields were duplicated instead of relinked to target fields");
        Require(AnyMethodCalls(slideRoot, "UpdateBreakEffect", "MineRuntime", "IsMine"),
            "SlideRoot.UpdateBreakEffect does not suppress Mine break flashing");
        Require(AnyMethodCalls(slideRoot, "NoteCheck", "MineRuntime", "ObserveRequiredCompletion")
                && slideRoot.Methods.Where(method => method.Name == "NoteCheck").Any(method => ReadsField(method, "_hitIndex") && WritesField(method, "_hitIndex")),
            "SlideRoot.NoteCheck does not preserve monotonic progress and final-region ownership");

        var slideFan = RequireType(module, "Monitor.SlideFan");
        Require(slideFan.Fields.Count(field => field.Name == "_hitIndex") == 1
                && slideFan.Fields.Count(field => field.Name == "_hitAreaList") == 1,
            "SlideFan Mine shadow fields were duplicated instead of relinked to target fields");
        Require(AnyMethodCalls(slideFan, "NoteCheck", "MineRuntime", "ObserveRequiredCompletion")
                && AnyMethodCalls(slideFan, "NoteCheck", "MineRuntime", "ObserveCompletion"),
            "SlideFan.NoteCheck does not track final-region ownership");

        var holdTypes = new[]
        {
            "Monitor.HoldNote",
            "Monitor.BreakHoldNote",
            "Monitor.TouchHoldC"
        };
        for (var i = 0; i < holdTypes.Length; i++)
        {
            var type = RequireType(module, holdTypes[i]);
            var effectiveNoteCheck = GetEffectiveMineNoteCheck(type);
            Require(Calls(effectiveNoteCheck, "MineRuntime", "MarkPlayerTriggered"),
                holdTypes[i] + ".NoteCheck does not lock valid player interaction to Miss");
        }

        Require(AnyMethodCalls(RequireType(module, "Monitor.HoldNote"), "Execute", "HoldNote", "__MineNoteCheck")
                && AnyMethodCalls(RequireType(module, "Monitor.BreakHoldNote"), "Execute", "BreakHoldNote", "__MineNoteCheck"),
            "Soflan Hold Execute paths bypass the Mine judgment helper");

        var noteBase = RequireType(module, "Monitor.NoteBase");
        Require(AnyMethodCalls(noteBase, "set_MonitorId", "MineRuntime", "PrepareRuntime"),
            "NoteBase.MonitorId setter does not clear stale Mine runtime state before initialization");
        Require(AnyMethodCalls(noteBase, "SetJudgeObject", "MineRuntime", "BindRuntimeFromIndex"),
            "NoteBase.SetJudgeObject does not bind Mine runtime state after initialization");
        Require(AnyMethodCalls(noteBase, "SetJudgeObject", "MineRuntime", "ApplyVisual"),
            "NoteBase.SetJudgeObject does not apply the final Mine visual state");
        Require(AnyMethodCalls(noteBase, "EndNote", "NoteBase", "__MineEndNote"),
            "NoteBase.EndNote is not composed with the Mine result/feedback lifecycle after Soflan patching");

        var soundGates = new[]
        {
            new[] { "Monitor.NoteBase", "PlayJudgeSe" },
            new[] { "Monitor.HoldNote", "PlayJudgeSe" },
            new[] { "Monitor.HoldNote", "PlayJudgeHeadSe" },
            new[] { "Monitor.BreakHoldNote", "PlayJudgeSe" },
            new[] { "Monitor.BreakHoldNote", "PlayJudgeHeadSe" },
            new[] { "Monitor.TouchNoteB", "PlayJudgeSe" },
            new[] { "Monitor.TouchNoteB", "ReserveTouchHoldLoopSe" },
            new[] { "Monitor.TouchHoldC", "PlayJudgeHeadSe" },
            new[] { "Monitor.SlideRoot", "PlayJudgeSe" },
            new[] { "Monitor.SlideRoot", "ReserveSlideTouchSe" }
        };
        for (var i = 0; i < soundGates.Length; i++)
        {
            var type = RequireType(module, soundGates[i][0]);
            Require(AnyMethodCalls(type, soundGates[i][1], "MineRuntime", "IsMine"),
                soundGates[i][0] + "." + soundGates[i][1] + " does not suppress Mine AutoPlay audio");
        }

        var hotTypes = new[]
        {
            "Monitor.NoteBase",
            "Monitor.HoldNote",
            "Monitor.BreakHoldNote",
            "Monitor.BreakNote",
            "Monitor.TouchNoteB",
            "Monitor.TouchHoldC",
            "Monitor.SlideRoot",
            "Monitor.SlideFan"
        };
        for (var i = 0; i < hotTypes.Length; i++)
        {
            var type = RequireType(module, hotTypes[i]);
            var effectiveNoteCheck = GetEffectiveMineNoteCheck(type);
            foreach (var method in type.Methods.Where(method => method.Name == "NoteCheck" || method.Name == "__MineNoteCheck"))
                Require(!CreatesDelegate(method), hotTypes[i] + ".NoteCheck allocates a delegate");
            Require(Calls(effectiveNoteCheck, "MineRuntime", "EnterPlayerNoteCheck")
                    && Calls(effectiveNoteCheck, "MineRuntime", "EnterAutomaticNoteCheck"),
                hotTypes[i] + ".NoteCheck does not contain both Mine judgment channels");
        }
    }

    private static MethodDefinition GetEffectiveMineNoteCheck(TypeDefinition type)
    {
        var noteCheck = type.Methods.FirstOrDefault(method => method.Name == "NoteCheck" && method.Parameters.Count == 0);
        Require(noteCheck != null && noteCheck.Body != null, type.FullName + ".NoteCheck is missing");

        var helper = type.Methods.FirstOrDefault(method => method.Name == "__MineNoteCheck" && method.Parameters.Count == 0);
        if (helper == null)
            return noteCheck;

        Require(Calls(noteCheck, type.Name, "__MineNoteCheck"),
            type.FullName + ".NoteCheck does not call the Mine helper after later patches were applied");
        return helper;
    }

    private static TypeDefinition RequireType(ModuleDefinition module, string fullName)
    {
        var type = module.GetType(fullName);
        Require(type != null, fullName + " is missing");
        return type;
    }

    private static IEnumerable<MethodDefinition> AllMethods(TypeDefinition type)
    {
        return type.Methods.Concat(type.NestedTypes.SelectMany(AllMethods));
    }

    private static bool AnyMethodCalls(TypeDefinition type, string methodName, string declaringTypeName, string calledName)
    {
        return AllMethods(type).Any(method => method.Name == methodName && Calls(method, declaringTypeName, calledName));
    }

    private static bool Calls(MethodDefinition method, string declaringTypeName, string calledName)
    {
        if (method?.Body == null)
            return false;

        return method.Body.Instructions.Any(instruction =>
        {
            if (instruction.OpCode != OpCodes.Call && instruction.OpCode != OpCodes.Callvirt)
                return false;
            var called = instruction.Operand as MethodReference;
            if (called == null || called.Name != calledName)
                return false;
            return declaringTypeName == null || called.DeclaringType.Name == declaringTypeName;
        });
    }

    private static bool CreatesDelegate(MethodDefinition method)
    {
        if (method?.Body == null)
            return false;

        return method.Body.Instructions.Any(instruction =>
            instruction.OpCode == OpCodes.Newobj
            && instruction.Operand is MethodReference constructor
            && (constructor.DeclaringType.FullName.StartsWith("System.Action", StringComparison.Ordinal)
                || constructor.DeclaringType.FullName.StartsWith("System.Func", StringComparison.Ordinal)));
    }

    private static bool WritesField(MethodDefinition method, string fieldName)
    {
        if (method?.Body == null)
            return false;

        return method.Body.Instructions.Any(instruction =>
            (instruction.OpCode == OpCodes.Stfld || instruction.OpCode == OpCodes.Stsfld)
            && instruction.Operand is FieldReference field
            && field.Name == fieldName);
    }

    private static bool ReadsField(MethodDefinition method, string fieldName)
    {
        if (method?.Body == null)
            return false;

        return method.Body.Instructions.Any(instruction =>
            (instruction.OpCode == OpCodes.Ldfld || instruction.OpCode == OpCodes.Ldsfld)
            && instruction.Operand is FieldReference field
            && field.Name == fieldName);
    }

    private static void AddDependencyDir(MonoModder modder, string directory)
    {
        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
            return;

        var fullPath = Path.GetFullPath(directory);
        if (modder.DependencyDirs == null)
            modder.DependencyDirs = new List<string>();
        if (!modder.DependencyDirs.Any(item => string.Equals(Path.GetFullPath(item), fullPath, StringComparison.OrdinalIgnoreCase)))
            modder.DependencyDirs.Add(fullPath);

        var resolver = modder.AssemblyResolver as BaseAssemblyResolver;
        if (resolver != null && !resolver.GetSearchDirectories().Any(item =>
            string.Equals(Path.GetFullPath(item), fullPath, StringComparison.OrdinalIgnoreCase)))
        {
            resolver.AddSearchDirectory(fullPath);
        }
    }

    private static void AddSiblingCoreDir(MonoModder modder, string directory)
    {
        if (string.IsNullOrEmpty(directory))
            return;

        var parent = Directory.GetParent(Path.GetFullPath(directory));
        if (parent == null)
            return;

        var core = Path.Combine(parent.FullName, "core");
        if (Directory.Exists(core))
            AddDependencyDir(modder, core);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static void PrintException(Exception exception, string indent)
    {
        if (exception == null)
            return;

        System.Console.Error.WriteLine(indent + exception.GetType().FullName + ": " + exception.Message);
        System.Console.Error.WriteLine(indent + exception.StackTrace);
        PrintException(exception.InnerException, indent + "  ");
    }
}
