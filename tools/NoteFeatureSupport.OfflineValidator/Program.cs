using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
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
        RequireType(module, "NoteFeatureSupport.ForceYellowRuntime");
        RequireType(module, "NoteFeatureSupport.PatchLog");
        ValidateShl(module);
        var noteModifierTailParser = RequireType(module, "NoteFeatureSupport.NoteModifierTailParser");
        var noteModifierChartLoader = RequireType(module, "NoteFeatureSupport.NoteModifierChartLoader");
        var mineChartLoader = RequireType(module, "NoteFeatureSupport.MineChartLoader");
        Require(AnyMethodCalls(noteModifierTailParser, "MatchesMarker", "String", "CompareOrdinal")
                && AnyMethodCalls(noteModifierTailParser, "TryParse", "StringBuilder", "Append"),
            "NoteModifierTailParser does not perform exact single-pass private marker parsing");
        Require(AnyMethodCalls(noteModifierChartLoader, "TryPrepare", "NoteModifierTailParser", "TryParse"),
            "NoteModifierChartLoader does not use the unified private tail parser");

        var noteData = RequireType(module, "Manager.NoteData");
        Require(noteData.Fields.Any(field => field.Name == "isMine"), "NoteData.isMine is missing");
        Require(noteData.Fields.Any(field => field.Name == "mineRecordOrdinal"), "NoteData.mineRecordOrdinal is missing");
        Require(noteData.Fields.Any(field => field.Name == "mineRawTail"), "NoteData.mineRawTail is missing");
        Require(noteData.Fields.Any(field => field.Name == "isForceYellow"), "NoteData.isForceYellow is missing");
        Require(noteData.Fields.Any(field => field.Name == "isForceYellowMovingStar"), "NoteData.isForceYellowMovingStar is missing");
        Require(noteData.Fields.Any(field => field.Name == "sourceRecordOrdinal"), "NoteData.sourceRecordOrdinal is missing");
        Require(noteData.Fields.Any(field => field.Name == "sourceRawTail"), "NoteData.sourceRawTail is missing");

        var notesReader = RequireType(module, "Manager.NotesReader");
        var modifierTailMap = notesReader.Fields.SingleOrDefault(field => field.Name == "noteModifierTailMap");
        Require(modifierTailMap != null, "NotesReader.noteModifierTailMap is missing");
        var getModifierTailMap = notesReader.Methods.SingleOrDefault(method => method.Name == "__NoteModifierGetTailMap");
        Require(getModifierTailMap != null
                && Calls(getModifierTailMap, "NoteModifierChartLoader", "CreateTailMap")
                && WritesField(getModifierTailMap, "noteModifierTailMap"),
            "NotesReader.__NoteModifierGetTailMap does not lazily initialize noteModifierTailMap");
        Require(AnyMethodCalls(notesReader, "loadMa2Main", null, "__NoteModifierGetTailMap")
                && AnyMethodCalls(notesReader, "loadNote", null, "__NoteModifierGetTailMap"),
            "NotesReader modifier wrappers do not initialize noteModifierTailMap before use");
        Require(!ReadsField(notesReader.Methods.Single(method => method.Name == "loadMa2Main"), "noteModifierTailMap")
                && !ReadsField(notesReader.Methods.Single(method => method.Name == "loadNote"), "noteModifierTailMap"),
            "NotesReader modifier wrappers still read noteModifierTailMap directly");
        var applyTailInfo = notesReader.Methods.SingleOrDefault(method => method.Name == "__NoteModifierApplyTailInfo");
        Require(applyTailInfo != null
                && WritesField(applyTailInfo, "isMine")
                && WritesField(applyTailInfo, "mineRecordOrdinal")
                && WritesField(applyTailInfo, "mineRawTail")
                && WritesField(applyTailInfo, "isForceYellow")
                && WritesField(applyTailInfo, "isForceYellowMovingStar")
                && WritesField(applyTailInfo, "sourceRecordOrdinal")
                && WritesField(applyTailInfo, "sourceRawTail")
                && AnyMethodCalls(notesReader, "loadNote", null, "__NoteModifierApplyTailInfo"),
            "loadNote does not overwrite all private modifier metadata on every loaded note");
        Require(AnyMethodCalls(notesReader, "loadMa2Main", "NoteModifierChartLoader", "TryPrepare"),
            "loadMa2Main does not validate private note modifier tails");
        Require(AnyMethodCalls(notesReader, "loadMa2Main", "MineVisual", "EnsureAvailable"), "loadMa2Main does not validate Mine resources");
        Require(AnyMethodCalls(notesReader, "loadMa2Main", "MineChartLoader", "TryNormalizeSlideChains"), "loadMa2Main does not validate Slide chains");
        Require(AnyMethodCalls(notesReader, "loadMa2Main", "NoteModifierChartLoader", "TryValidateAndNormalizeYellow"),
            "loadMa2Main does not validate and normalize Force Yellow chains");
        Require(AnyMethodCalls(notesReader, "calcEach", null, "orig_calcEach"), "calcEach wrapper does not call the original Each builder");
        Require(AnyMethodCalls(notesReader, "loadNote", null, "set_Item"), "loadNote does not sanitize the MA2 tail before original parsing");
        Require(AllMethods(notesReader).Any(method => Calls(method, null, "__SoflanLoadNote")), "Soflan loadNote hook is missing from the Mine patch chain");
        Require(AllMethods(notesReader).Any(method => Calls(method, null, "__SoflanClearPlayer")), "Soflan loadMa2Main clear hook is missing");
        var effectiveLoadMa2Main = notesReader.Methods.Single(method => method.Name == "loadMa2Main");
        var rollbackChartLoad = notesReader.Methods.SingleOrDefault(method =>
            method.Name == "__NoteFeatureRollbackChartLoad" && method.Parameters.Count == 0);
        Require(rollbackChartLoad != null
                && CountCalls(effectiveLoadMa2Main, null, "__NoteFeatureRollbackChartLoad") == 5
                && CountCalls(effectiveLoadMa2Main, null, "init") == 0
                && CountCalls(rollbackChartLoad, null, "init") == 1
                && CountCalls(rollbackChartLoad, null, "__SoflanResetPlayer") == 1,
            "NoteFeature rejection paths do not share the Soflan-aware rollback seam");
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

        var yellowNoteTypes = new[]
        {
            "Monitor.TapNote",
            "Monitor.TouchNoteC",
            "Monitor.TouchHoldC",
            "Monitor.StarNote"
        };
        for (var i = 0; i < yellowNoteTypes.Length; i++)
        {
            var type = RequireType(module, yellowNoteTypes[i]);
            Require(AnyMethodCalls(type, "Initialize", "ForceYellowRuntime", "IsForceYellow")
                    && type.Methods.Where(method => method.Name == "Initialize").Any(method => WritesField(method, "EachFlag")),
                yellowNoteTypes[i] + ".Initialize does not apply Yellow appearance while restoring logical EachFlag");
        }

        var slideRoot = RequireType(module, "Monitor.SlideRoot");
        Require(slideRoot.Fields.Count(field => field.Name == "_hitIndex") == 1
                && slideRoot.Fields.Count(field => field.Name == "_hitAreaList") == 1
                && slideRoot.Fields.Count(field => field.Name == "_spriteRenders") == 1
                && slideRoot.Fields.Count(field => field.Name == "_slideVecListList") == 1,
            "SlideRoot patch shadow fields were duplicated instead of relinked to target fields");
        Require(AnyMethodCalls(slideRoot, "__ApplyForceYellowAppearance", "ForceYellowRuntime", "IsForceYellow")
                && AnyMethodCalls(slideRoot, "__ApplyForceYellowAppearance", "ForceYellowRuntime", "IsForceYellowMovingStar")
                && AnyMethodCalls(slideRoot, "__ApplyForceYellowAppearance", "GameNoteImageContainer", "get_EachSlide")
                && AnyMethodCalls(slideRoot, "Initialize", "SlideRoot", "__ApplyForceYellowAppearance"),
            "SlideRoot does not independently map moving-star and per-segment Yellow appearance");
        Require(AnyMethodCalls(slideRoot, "UpdateBreakEffect", "MineRuntime", "IsMine"),
            "SlideRoot.UpdateBreakEffect does not suppress Mine break flashing");
        Require(AnyMethodCalls(slideRoot, "NoteCheck", "MineRuntime", "ObserveRequiredCompletion")
                && slideRoot.Methods.Where(method => method.Name == "NoteCheck").Any(method => ReadsField(method, "_hitIndex") && WritesField(method, "_hitIndex")),
            "SlideRoot.NoteCheck does not preserve monotonic progress and final-region ownership");

        var slideFan = RequireType(module, "Monitor.SlideFan");
        Require(slideFan.Fields.Count(field => field.Name == "_hitIndex") == 1
                && slideFan.Fields.Count(field => field.Name == "_hitAreaList") == 1
                && slideFan.Fields.Count(field => field.Name == "_laneColor") == 1
                && slideFan.Fields.Count(field => field.Name == "_defaultColor") == 1
                && slideFan.Fields.Count(field => field.Name == "_spriteLines") == 1,
            "SlideFan patch shadow fields were duplicated instead of relinked to target fields");
        Require(AnyMethodCalls(slideFan, "__ApplyForceYellowAppearance", "ForceYellowRuntime", "IsForceYellow")
                && AnyMethodCalls(slideFan, "__ApplyForceYellowAppearance", "ForceYellowRuntime", "IsForceYellowMovingStar")
                && AnyMethodCalls(slideFan, "Initialize", "SlideFan", "__ApplyForceYellowAppearance"),
            "SlideFan does not independently map moving-star and path Yellow appearance");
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
        Require(AnyMethodCalls(noteBase, "SetJudgeObject", "ForceYellowRuntime", "FindNote")
                && AnyMethodCalls(noteBase, "SetJudgeObject", "ForceYellowRuntime", "IsForceYellow")
                && noteBase.Methods.Where(method => method.Name == "SetJudgeObject").Any(method => WritesField(method, "EachFlag")),
            "NoteBase.SetJudgeObject does not restore Yellow appearance after later Initialize wrappers");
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

    private static void ValidateShl(ModuleDefinition module)
    {
        var recordId = RequireType(module, "Manager.Ma2fileRecordID");
        var recordDef = recordId.NestedTypes.Single(type => type.Name == "Def");
        var shlRecords = new[]
        {
            new[] { "SHL", "143", "5" },
            new[] { "NMSHL", "144", "5" },
            new[] { "BRSHL", "145", "14" },
            new[] { "EXSHL", "146", "15" },
            new[] { "BXSHL", "147", "16" },
            new[] { "CNSHL", "148", "18" }
        };
        for (var i = 0; i < shlRecords.Length; i++)
            RequireEnumLiteral(recordDef, shlRecords[i][0], int.Parse(shlRecords[i][1]));
        RequireEnumLiteral(recordDef, "End", 149);

        var slideType = RequireType(module, "Manager.SlideType");
        RequireEnumLiteral(slideType, "Slide_SHL", 14);
        RequireEnumLiteral(slideType, "Slide_MAX", 15);

        var recordData = recordId.NestedTypes.Single(type => type.Name == "Ma2fileRecord_Data");
        var recordDataField = recordId.Fields.Single(field => field.Name == "s_Ma2fileRecord_Data");
        var recordStaticConstructor = recordId.Methods.Single(method => method.IsConstructor && method.IsStatic);
        var arrayAllocations = recordStaticConstructor.Body.Instructions.Where(instruction =>
            instruction.OpCode == OpCodes.Newarr
            && instruction.Operand is TypeReference elementType
            && elementType.FullName == recordData.FullName).ToList();
        Require(arrayAllocations.Count == 1
                && arrayAllocations[0].Previous != null
                && GetIntConstant(arrayAllocations[0].Previous) == 149,
            "Ma2fileRecordID metadata array was not expanded to 149 entries");
        Require(recordStaticConstructor.Body.Instructions.Count(instruction =>
                instruction.OpCode == OpCodes.Stsfld
                && instruction.Operand is FieldReference field
                && field.Name == recordDataField.Name) == 1,
            "Ma2fileRecordID metadata array assignment is invalid");

        for (var i = 0; i < shlRecords.Length; i++)
        {
            ValidateShlRecordInitializer(
                recordStaticConstructor,
                shlRecords[i][0],
                int.Parse(shlRecords[i][1]),
                int.Parse(shlRecords[i][2]));
        }

        RequireMethodConstants(recordId, "findID", 1, 149);
        RequireMethodConstants(recordId, "clamp", 0, 149, 148);
        RequireMethodConstants(recordId, "getClampValue", 0, 149, 148);
        RequireMethodConstants(recordId, "isValid", 0, 149);
        var recordExtensions = RequireType(module, "Manager.Ma2fileRecordID_Extension");
        RequireMethodConstants(recordExtensions, "isValid", 1, 149);

        var resource = module.Resources
            .OfType<EmbeddedResource>()
            .SingleOrDefault(item => item.Name == "NoteFeatureSupport.SHL_1.svg");
        Require(resource != null, "embedded NoteFeatureSupport.SHL_1.svg resource is missing");
        var resourceBytes = resource.GetResourceData();
        Require(resourceBytes.Length > 0, "embedded SHL resource is empty");
        var document = new XmlDocument
        {
            XmlResolver = null
        };
        using (var stream = new MemoryStream(resourceBytes, writable: false))
            document.Load(stream);
        var polylines = document.GetElementsByTagName("polyline");
        Require(polylines.Count == 1 && polylines[0] is XmlElement,
            "embedded SHL resource does not contain exactly one polyline");
        var points = ((XmlElement)polylines[0]).GetAttribute("points").Trim();
        Require(points == "723.733,96.43 540,540 723.733,96.43",
            "embedded SHL polyline geometry changed unexpectedly");

        var embeddedResource = RequireType(module, "NoteFeatureSupport.ShlEmbeddedResource");
        Require(AnyMethodCalls(embeddedResource, "OpenResourceStream", "Assembly", "GetManifestResourceStream"),
            "ShlEmbeddedResource does not read the Assembly-CSharp manifest resource");
        Require(AnyMethodCalls(embeddedResource, "Load", "XmlDocument", "Load"),
            "ShlEmbeddedResource.Load does not load XML from the embedded stream");
        var shlCommand = RequireType(module, "NoteFeatureSupport.ShlCommand");
        Require(shlCommand.Fields.Any(field => field.Name == "SlideTypeValue" && Convert.ToInt32(field.Constant) == 14),
            "ShlCommand.SlideTypeValue is invalid");

        var slideManagerSupport = RequireType(module, "NoteFeatureSupport.ShlSlideManagerSupport");
        Require(AnyMethodCalls(slideManagerSupport, "Register", null, "CreateDataPaths")
                && AnyMethodCalls(slideManagerSupport, "Register", null, "CreateHitAreas"),
            "SHL SlideManager registration does not add both path and hit-area data");
        var slideManager = RequireType(module, "Manager.SlideManager");
        var slideConstructor = slideManager.Methods.Single(method =>
            method.IsConstructor && !method.IsStatic && method.Parameters.Count == 0);
        Require(Calls(slideConstructor, "ShlSlideManagerSupport", "Register"),
            "SlideManager constructor does not register SHL data");
        var loadXml = slideManager.Methods.Single(method => method.Name == "loadXML" && method.Parameters.Count == 2);
        Require(Calls(loadXml, "ShlEmbeddedResource", "Exists")
                && Calls(loadXml, "ShlEmbeddedResource", "Load"),
            "SlideManager.loadXML was not relinked to embedded SHL resource helpers");
        Require(!Calls(loadXml, "File", "Exists"),
            "SlideManager.loadXML still calls File.Exists directly");

        var shlChartLoader = RequireType(module, "NoteFeatureSupport.ShlChartLoader");
        Require(AnyMethodCalls(shlChartLoader, "TryValidate", "ShlCommand", "TryValidatePositions")
                && AnyMethodCalls(shlChartLoader, "TryValidate", "ShlEmbeddedResource", "EnsureAvailable")
                && AnyMethodCalls(shlChartLoader, "TryValidate", "ShlSlideManagerSupport", "EnsureReady"),
            "ShlChartLoader does not enforce positions and runtime availability");
        var notesReader = RequireType(module, "Manager.NotesReader");
        Require(AnyMethodCalls(notesReader, "loadMa2Main", "ShlChartLoader", "TryValidate"),
            "NotesReader.loadMa2Main does not validate SHL records");
        Require(AnyMethodCalls(notesReader, "ConvertMirrorSlide", "ShlCommand", "IsSlideType"),
            "NotesReader.ConvertMirrorSlide does not preserve Slide_SHL");
    }

    private static void ValidateShlRecordInitializer(
        MethodDefinition staticConstructor,
        string enumName,
        int recordValue,
        int notesType)
    {
        var instructions = staticConstructor.Body.Instructions;
        var tagInstruction = instructions.SingleOrDefault(instruction =>
            instruction.OpCode == OpCodes.Ldstr && (string)instruction.Operand == enumName);
        Require(tagInstruction != null, "SHL metadata tag is missing: " + enumName);
        var index = instructions.IndexOf(tagInstruction);
        Require(index >= 2 && index + 14 < instructions.Count,
            "SHL metadata initializer is truncated: " + enumName);
        Require(GetIntConstant(instructions[index - 2]) == recordValue
                && GetIntConstant(instructions[index - 1]) == recordValue,
            "SHL metadata index/value mismatch: " + enumName);
        Require(instructions[index + 1].OpCode == OpCodes.Ldstr
                && GetIntConstant(instructions[index + 2]) == notesType
                && GetIntConstant(instructions[index + 3]) == 14
                && GetIntConstant(instructions[index + 4]) == 7
                && GetIntConstant(instructions[index + 5]) == 2,
            "SHL metadata type/schema mismatch: " + enumName);
        for (var i = 6; i <= 11; i++)
            Require(GetIntConstant(instructions[index + i]) == 2, "SHL INT parameter mismatch: " + enumName);
        Require(GetIntConstant(instructions[index + 12]) == -1
                && instructions[index + 13].OpCode == OpCodes.Newobj
                && instructions[index + 14].OpCode == OpCodes.Stelem_Any,
            "SHL metadata tail schema mismatch: " + enumName);
    }

    private static void RequireEnumLiteral(TypeDefinition enumType, string fieldName, int expectedValue)
    {
        var field = enumType.Fields.SingleOrDefault(candidate => candidate.Name == fieldName);
        Require(field != null && field.HasConstant && Convert.ToInt32(field.Constant) == expectedValue,
            $"enum literal mismatch: {enumType.FullName}.{fieldName}={field?.Constant}, expected {expectedValue}");
    }

    private static void RequireMethodConstants(
        TypeDefinition type,
        string methodName,
        int parameterCount,
        params int[] expectedValues)
    {
        var method = type.Methods.Single(candidate =>
            candidate.Name == methodName && candidate.Parameters.Count == parameterCount && candidate.Body != null);
        for (var i = 0; i < expectedValues.Length; i++)
        {
            var expected = expectedValues[i];
            Require(method.Body.Instructions.Any(instruction => TryGetIntConstant(instruction, out var value) && value == expected),
                $"{type.FullName}.{methodName} does not contain boundary constant {expected}");
        }
    }

    private static int GetIntConstant(Instruction instruction)
    {
        Require(TryGetIntConstant(instruction, out var value),
            "instruction is not an integer constant: " + instruction?.OpCode.Code);
        return value;
    }

    private static bool TryGetIntConstant(Instruction instruction, out int value)
    {
        value = 0;
        if (instruction == null)
            return false;
        if (instruction.OpCode == OpCodes.Ldc_I4_M1)
            value = -1;
        else if (instruction.OpCode == OpCodes.Ldc_I4_0)
            value = 0;
        else if (instruction.OpCode == OpCodes.Ldc_I4_1)
            value = 1;
        else if (instruction.OpCode == OpCodes.Ldc_I4_2)
            value = 2;
        else if (instruction.OpCode == OpCodes.Ldc_I4_3)
            value = 3;
        else if (instruction.OpCode == OpCodes.Ldc_I4_4)
            value = 4;
        else if (instruction.OpCode == OpCodes.Ldc_I4_5)
            value = 5;
        else if (instruction.OpCode == OpCodes.Ldc_I4_6)
            value = 6;
        else if (instruction.OpCode == OpCodes.Ldc_I4_7)
            value = 7;
        else if (instruction.OpCode == OpCodes.Ldc_I4_8)
            value = 8;
        else if (instruction.OpCode == OpCodes.Ldc_I4_S)
            value = Convert.ToInt32(instruction.Operand);
        else if (instruction.OpCode == OpCodes.Ldc_I4)
            value = Convert.ToInt32(instruction.Operand);
        else
            return false;
        return true;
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
        return CountCalls(method, declaringTypeName, calledName) > 0;
    }

    private static int CountCalls(MethodDefinition method, string declaringTypeName, string calledName)
    {
        if (method?.Body == null)
            return 0;

        return method.Body.Instructions.Count(instruction =>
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
        if (string.IsNullOrEmpty(directory) || !LCPackage.Manager.DirectoryExist(directory))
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

        var parent = Path.GetDirectoryName(Path.GetFullPath(directory));
        if (string.IsNullOrEmpty(parent))
            return;

        var core = Path.Combine(parent, "core");
        if (LCPackage.Manager.DirectoryExist(core))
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
