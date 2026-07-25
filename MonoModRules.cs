// MonoModRules — 在所有普通 patch 方法完成复制后，修复 Mine 与后序 Soflan 同名包装的调用链。
// 旧版 MonoMod 对同一方法的多个 orig_ 包装不能稳定串联，因此保留唯一 Mine helper，
// 再把最终外层包装中的 orig_ 调用重定向到 helper；helper 内部继续调用真正的原版方法。
using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.InlineRT;

namespace MonoMod
{
    public class MonoModRules
    {
        static MonoModRules()
        {
            var modder = MonoModRulesManager.Modder;
            modder.PostProcessors += PostProcess;
        }

        private static void PostProcess(MonoModder modder)
        {
            var module = modder.Module;

            ApplyShlSupport(module);

            RelinkRequiredWrapper(module, "Monitor.NoteBase", "NoteCheck", 0, "orig_NoteCheck", "__MineNoteCheck");
            RelinkRequiredWrapper(module, "Monitor.NoteBase", "EndNote", 0, "orig_EndNote", "__MineEndNote");
            RelinkRequiredWrapper(module, "Monitor.BreakNote", "NoteCheck", 0, "orig_NoteCheck", "__MineNoteCheck");
            RelinkRequiredWrapper(module, "Monitor.HoldNote", "NoteCheck", 0, "orig_NoteCheck", "__MineNoteCheck");
            RelinkRequiredWrapper(module, "Monitor.BreakHoldNote", "NoteCheck", 0, "orig_NoteCheck", "__MineNoteCheck");

            // Soflan Hold 的专用 Execute 路径会直接调用 orig_NoteCheck，必须一并经过 Mine helper。
            RelinkOptionalCalls(module, "Monitor.HoldNote", "Execute", 0, "orig_NoteCheck", "__MineNoteCheck");
            RelinkOptionalCalls(module, "Monitor.BreakHoldNote", "Execute", 0, "orig_NoteCheck", "__MineNoteCheck");
        }

        private static void ApplyShlSupport(ModuleDefinition module)
        {
            var recordType = RequireType(module, "Manager.Ma2fileRecordID");
            var recordEnum = RequireNestedType(recordType, "Def");
            AddEnumLiteral(recordEnum, "SHL", 143, "End");
            AddEnumLiteral(recordEnum, "NMSHL", 144, "End");
            AddEnumLiteral(recordEnum, "BRSHL", 145, "End");
            AddEnumLiteral(recordEnum, "EXSHL", 146, "End");
            AddEnumLiteral(recordEnum, "BXSHL", 147, "End");
            AddEnumLiteral(recordEnum, "CNSHL", 148, "End");
            SetEnumLiteral(recordEnum, "End", 143, 149);

            var slideType = RequireType(module, "Manager.SlideType");
            AddEnumLiteral(slideType, "Slide_SHL", 14, "Slide_MAX");
            SetEnumLiteral(slideType, "Slide_MAX", 14, 15);

            ExtendMa2RecordData(recordType);
            PatchSingleIntConstant(recordType, "findID", 1, 143, 149);
            PatchSingleIntConstant(recordType, "clamp", 0, 143, 149);
            PatchSingleIntConstant(recordType, "clamp", 0, 142, 148);
            PatchSingleIntConstant(recordType, "getClampValue", 0, 143, 149);
            PatchSingleIntConstant(recordType, "getClampValue", 0, 142, 148);
            PatchSingleIntConstant(recordType, "isValid", 0, 143, 149);

            var recordExtensions = RequireType(module, "Manager.Ma2fileRecordID_Extension");
            PatchSingleIntConstant(recordExtensions, "isValid", 1, 143, 149);

            RelinkSlideXmlLoading(module);
            InjectSlideManagerRegistration(module);

            System.Console.WriteLine(
                "[SHLRules] added SHL, NMSHL, BRSHL, EXSHL, BXSHL and CNSHL record metadata");
        }

        private static void ExtendMa2RecordData(TypeDefinition recordType)
        {
            var dataType = RequireNestedType(recordType, "Ma2fileRecord_Data");
            var dataField = recordType.Fields.SingleOrDefault(field => field.Name == "s_Ma2fileRecord_Data")
                ?? throw new Exception("[SHLRules] Ma2fileRecordID.s_Ma2fileRecord_Data is missing");
            var staticConstructor = recordType.Methods.SingleOrDefault(method => method.IsConstructor && method.IsStatic)
                ?? throw new Exception("[SHLRules] Ma2fileRecordID static constructor is missing");
            if (staticConstructor.Body == null)
                throw new Exception("[SHLRules] Ma2fileRecordID static constructor has no body");

            var newArrays = staticConstructor.Body.Instructions
                .Where(instruction => instruction.OpCode == OpCodes.Newarr
                    && instruction.Operand is TypeReference elementType
                    && elementType.FullName == dataType.FullName)
                .ToList();
            if (newArrays.Count != 1 || newArrays[0].Previous == null)
                throw new Exception("[SHLRules] Ma2fileRecordID data array allocation anchor is not unique");

            var arrayLengthInstruction = newArrays[0].Previous;
            if (!TryGetIntConstant(arrayLengthInstruction, out var arrayLength) || arrayLength != 143)
            {
                throw new Exception(
                    $"[SHLRules] expected Ma2fileRecordID data length 143, actual {DescribeConstant(arrayLengthInstruction)}");
            }
            SetIntConstant(arrayLengthInstruction, 149);

            var assignments = staticConstructor.Body.Instructions
                .Where(instruction => instruction.OpCode == OpCodes.Stsfld
                    && instruction.Operand is FieldReference field
                    && field.Name == dataField.Name)
                .ToList();
            if (assignments.Count != 1)
                throw new Exception("[SHLRules] Ma2fileRecordID data assignment anchor is not unique");

            var dataConstructor = dataType.Methods.SingleOrDefault(method =>
                method.IsConstructor && !method.IsStatic && method.Parameters.Count == 14)
                ?? throw new Exception("[SHLRules] Ma2fileRecord_Data constructor signature is missing");
            var il = staticConstructor.Body.GetILProcessor();
            var assignment = assignments[0];
            foreach (var record in GetShlRecords())
                InsertRecordInitializer(il, assignment, dataConstructor, dataType, record);

            staticConstructor.Body.MaxStackSize = Math.Max(staticConstructor.Body.MaxStackSize, 18);
        }

        private static IEnumerable<ShlRecordDefinition> GetShlRecords()
        {
            yield return new ShlRecordDefinition(143, "SHL", "スライド：SHL", 5);
            yield return new ShlRecordDefinition(144, "NMSHL", "通常スライド：SHL", 5);
            yield return new ShlRecordDefinition(145, "BRSHL", "ブレイクスライド：SHL", 14);
            yield return new ShlRecordDefinition(146, "EXSHL", "EXスライド：SHL", 15);
            yield return new ShlRecordDefinition(147, "BXSHL", "EXブレイクスライド：SHL", 16);
            yield return new ShlRecordDefinition(148, "CNSHL", "接続スライド：SHL", 18);
        }

        private static void InsertRecordInitializer(
            ILProcessor il,
            Instruction assignment,
            MethodReference dataConstructor,
            TypeReference dataType,
            ShlRecordDefinition record)
        {
            // The generated static initializer keeps the array on the stack until the final stsfld.
            il.InsertBefore(assignment, il.Create(OpCodes.Dup));
            il.InsertBefore(assignment, il.Create(OpCodes.Ldc_I4, record.Value));
            il.InsertBefore(assignment, il.Create(OpCodes.Ldc_I4, record.Value));
            il.InsertBefore(assignment, il.Create(OpCodes.Ldstr, record.EnumName));
            il.InsertBefore(assignment, il.Create(OpCodes.Ldstr, record.DisplayName));
            il.InsertBefore(assignment, il.Create(OpCodes.Ldc_I4, record.NotesType));
            il.InsertBefore(assignment, il.Create(OpCodes.Ldc_I4, 14));
            il.InsertBefore(assignment, il.Create(OpCodes.Ldc_I4, 7));
            il.InsertBefore(assignment, il.Create(OpCodes.Ldc_I4, 2));
            for (var i = 0; i < 6; i++)
                il.InsertBefore(assignment, il.Create(OpCodes.Ldc_I4, 2));
            il.InsertBefore(assignment, il.Create(OpCodes.Ldc_I4_M1));
            il.InsertBefore(assignment, il.Create(OpCodes.Newobj, dataConstructor));
            il.InsertBefore(assignment, il.Create(OpCodes.Stelem_Any, dataType));
        }

        private static void RelinkSlideXmlLoading(ModuleDefinition module)
        {
            var slideManager = RequireType(module, "Manager.SlideManager");
            var loadXml = slideManager.Methods.SingleOrDefault(method =>
                method.Name == "loadXML" && method.Parameters.Count == 2 && method.Body != null)
                ?? throw new Exception("[SHLRules] SlideManager.loadXML/2 is missing");
            var resourceType = RequireType(module, "NoteFeatureSupport.ShlEmbeddedResource");
            var existsHelper = resourceType.Methods.SingleOrDefault(method =>
                method.Name == "Exists" && method.Parameters.Count == 1)
                ?? throw new Exception("[SHLRules] ShlEmbeddedResource.Exists/1 is missing");
            var loadHelper = resourceType.Methods.SingleOrDefault(method =>
                method.Name == "Load" && method.Parameters.Count == 2)
                ?? throw new Exception("[SHLRules] ShlEmbeddedResource.Load/2 is missing");

            RelinkExactCall(
                loadXml,
                "System.IO.File",
                "Exists",
                1,
                existsHelper,
                "File.Exists(string)");
            RelinkExactCall(
                loadXml,
                "System.Xml.XmlDocument",
                "Load",
                1,
                loadHelper,
                "XmlDocument.Load(string)");
        }

        private static void RelinkExactCall(
            MethodDefinition method,
            string declaringType,
            string calledName,
            int calledParameterCount,
            MethodDefinition replacement,
            string description)
        {
            var matches = method.Body.Instructions.Where(instruction =>
            {
                if ((instruction.OpCode != OpCodes.Call && instruction.OpCode != OpCodes.Callvirt)
                    || !(instruction.Operand is MethodReference called))
                {
                    return false;
                }

                return called.DeclaringType.FullName == declaringType
                    && called.Name == calledName
                    && called.Parameters.Count == calledParameterCount;
            }).ToList();

            if (matches.Count != 1)
            {
                throw new Exception(
                    $"[SHLRules] {method.DeclaringType.FullName}::{method.Name} expected one {description} call, actual {matches.Count}");
            }

            matches[0].OpCode = OpCodes.Call;
            matches[0].Operand = replacement;
        }

        private static void InjectSlideManagerRegistration(ModuleDefinition module)
        {
            var slideManager = RequireType(module, "Manager.SlideManager");
            var constructor = slideManager.Methods.SingleOrDefault(method =>
                method.IsConstructor && !method.IsStatic && method.Parameters.Count == 0 && method.Body != null)
                ?? throw new Exception("[SHLRules] SlideManager::.ctor/0 is missing");
            var supportType = RequireType(module, "NoteFeatureSupport.ShlSlideManagerSupport");
            var register = supportType.Methods.SingleOrDefault(method =>
                method.Name == "Register" && method.Parameters.Count == 1)
                ?? throw new Exception("[SHLRules] ShlSlideManagerSupport.Register/1 is missing");
            var returns = constructor.Body.Instructions
                .Where(instruction => instruction.OpCode == OpCodes.Ret)
                .ToList();
            if (returns.Count != 1)
                throw new Exception($"[SHLRules] SlideManager::.ctor expected one return, actual {returns.Count}");

            var il = constructor.Body.GetILProcessor();
            il.InsertBefore(returns[0], il.Create(OpCodes.Ldarg_0));
            il.InsertBefore(returns[0], il.Create(OpCodes.Call, register));
            constructor.Body.MaxStackSize = Math.Max(constructor.Body.MaxStackSize, 1);
        }

        private static void AddEnumLiteral(
            TypeDefinition enumType,
            string fieldName,
            int value,
            string insertBeforeField)
        {
            var existing = enumType.Fields.SingleOrDefault(field => field.Name == fieldName);
            if (existing != null)
            {
                if (!existing.HasConstant || Convert.ToInt32(existing.Constant) != value)
                    throw new Exception($"[SHLRules] conflicting enum literal {enumType.FullName}.{fieldName}");
                return;
            }

            var anchor = enumType.Fields.SingleOrDefault(field => field.Name == insertBeforeField)
                ?? throw new Exception($"[SHLRules] enum anchor missing: {enumType.FullName}.{insertBeforeField}");
            var field = new FieldDefinition(fieldName, anchor.Attributes, enumType)
            {
                Constant = value
            };
            enumType.Fields.Insert(enumType.Fields.IndexOf(anchor), field);
        }

        private static void SetEnumLiteral(
            TypeDefinition enumType,
            string fieldName,
            int expectedValue,
            int replacementValue)
        {
            var field = enumType.Fields.SingleOrDefault(candidate => candidate.Name == fieldName)
                ?? throw new Exception($"[SHLRules] enum literal missing: {enumType.FullName}.{fieldName}");
            if (!field.HasConstant || Convert.ToInt32(field.Constant) != expectedValue)
            {
                throw new Exception(
                    $"[SHLRules] expected {enumType.FullName}.{fieldName}={expectedValue}, actual {field.Constant}");
            }
            field.Constant = replacementValue;
        }

        private static void PatchSingleIntConstant(
            TypeDefinition type,
            string methodName,
            int parameterCount,
            int expectedValue,
            int replacementValue)
        {
            var method = type.Methods.SingleOrDefault(candidate =>
                candidate.Name == methodName
                && candidate.Parameters.Count == parameterCount
                && candidate.Body != null)
                ?? throw new Exception(
                    $"[SHLRules] method not found: {type.FullName}::{methodName}/{parameterCount}");
            var matches = method.Body.Instructions
                .Where(instruction => TryGetIntConstant(instruction, out var value) && value == expectedValue)
                .ToList();
            if (matches.Count != 1)
            {
                throw new Exception(
                    $"[SHLRules] {type.FullName}::{methodName}/{parameterCount} expected one "
                    + $"integer constant {expectedValue}, actual {matches.Count}");
            }
            SetIntConstant(matches[0], replacementValue);
        }

        private static TypeDefinition RequireType(ModuleDefinition module, string fullName)
        {
            return module.GetType(fullName)
                ?? module.Types.SelectMany(GetSelfAndNestedTypes)
                    .SingleOrDefault(type => type.FullName == fullName)
                ?? throw new Exception($"[SHLRules] type not found: {fullName}");
        }

        private static IEnumerable<TypeDefinition> GetSelfAndNestedTypes(TypeDefinition type)
        {
            yield return type;
            foreach (var nested in type.NestedTypes.SelectMany(GetSelfAndNestedTypes))
                yield return nested;
        }

        private static TypeDefinition RequireNestedType(TypeDefinition parent, string name)
        {
            return parent.NestedTypes.SingleOrDefault(type => type.Name == name)
                ?? throw new Exception($"[SHLRules] nested type not found: {parent.FullName}/{name}");
        }

        private static bool TryGetIntConstant(Instruction instruction, out int value)
        {
            value = 0;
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
                value = (int)instruction.Operand;
            else
                return false;
            return true;
        }

        private static void SetIntConstant(Instruction instruction, int value)
        {
            instruction.OpCode = OpCodes.Ldc_I4;
            instruction.Operand = value;
        }

        private static string DescribeConstant(Instruction instruction)
        {
            return TryGetIntConstant(instruction, out var value)
                ? value.ToString()
                : instruction.OpCode.Code.ToString();
        }

        private sealed class ShlRecordDefinition
        {
            internal ShlRecordDefinition(int value, string enumName, string displayName, int notesType)
            {
                Value = value;
                EnumName = enumName;
                DisplayName = displayName;
                NotesType = notesType;
            }

            internal int Value { get; }
            internal string EnumName { get; }
            internal string DisplayName { get; }
            internal int NotesType { get; }
        }

        private static void RelinkRequiredWrapper(
            ModuleDefinition module,
            string typeName,
            string methodName,
            int parameterCount,
            string originalCallName,
            string helperName)
        {
            var replaced = RelinkCalls(
                module,
                typeName,
                methodName,
                parameterCount,
                originalCallName,
                helperName,
                out var alreadyLinked);
            if (replaced == 0 && !alreadyLinked)
            {
                throw new Exception(
                    $"[MineRules] {typeName}::{methodName}/{parameterCount} does not call "
                    + $"{originalCallName} or {helperName}");
            }
        }

        private static void RelinkOptionalCalls(
            ModuleDefinition module,
            string typeName,
            string methodName,
            int parameterCount,
            string originalCallName,
            string helperName)
        {
            RelinkCalls(
                module,
                typeName,
                methodName,
                parameterCount,
                originalCallName,
                helperName,
                out _);
        }

        private static int RelinkCalls(
            ModuleDefinition module,
            string typeName,
            string methodName,
            int parameterCount,
            string originalCallName,
            string helperName,
            out bool alreadyLinked)
        {
            var type = module.GetType(typeName)
                ?? throw new Exception($"[MineRules] type not found: {typeName}");
            var method = type.Methods.FirstOrDefault(candidate =>
                candidate.Name == methodName
                && candidate.Parameters.Count == parameterCount
                && candidate.Body != null)
                ?? throw new Exception($"[MineRules] method not found: {typeName}::{methodName}/{parameterCount}");
            var helper = type.Methods.FirstOrDefault(candidate =>
                candidate.Name == helperName
                && candidate.Parameters.Count == parameterCount
                && candidate.Body != null)
                ?? throw new Exception($"[MineRules] helper not found: {typeName}::{helperName}/{parameterCount}");

            alreadyLinked = false;
            var replaced = 0;
            foreach (var instruction in method.Body.Instructions)
            {
                if ((instruction.OpCode != OpCodes.Call && instruction.OpCode != OpCodes.Callvirt)
                    || !(instruction.Operand is MethodReference called))
                {
                    continue;
                }

                if (called.Name == helperName)
                {
                    alreadyLinked = true;
                    continue;
                }

                if (called.Name != originalCallName)
                    continue;

                instruction.OpCode = OpCodes.Call;
                instruction.Operand = helper;
                replaced++;
            }

            if (replaced > 0)
            {
                System.Console.WriteLine(
                    $"[MineRules] relinked {typeName}::{methodName}/{parameterCount}: "
                    + $"{originalCallName} -> {helperName} ({replaced})");
            }

            return replaced;
        }
    }
}
