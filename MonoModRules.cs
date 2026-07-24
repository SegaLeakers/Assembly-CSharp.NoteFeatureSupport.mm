// MonoModRules — 在所有普通 patch 方法完成复制后，修复 Mine 与后序 Soflan 同名包装的调用链。
// 旧版 MonoMod 对同一方法的多个 orig_ 包装不能稳定串联，因此保留唯一 Mine helper，
// 再把最终外层包装中的 orig_ 调用重定向到 helper；helper 内部继续调用真正的原版方法。
using System;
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

            RelinkRequiredWrapper(module, "Monitor.NoteBase", "NoteCheck", 0, "orig_NoteCheck", "__MineNoteCheck");
            RelinkRequiredWrapper(module, "Monitor.NoteBase", "EndNote", 0, "orig_EndNote", "__MineEndNote");
            RelinkRequiredWrapper(module, "Monitor.BreakNote", "NoteCheck", 0, "orig_NoteCheck", "__MineNoteCheck");
            RelinkRequiredWrapper(module, "Monitor.HoldNote", "NoteCheck", 0, "orig_NoteCheck", "__MineNoteCheck");
            RelinkRequiredWrapper(module, "Monitor.BreakHoldNote", "NoteCheck", 0, "orig_NoteCheck", "__MineNoteCheck");

            // Soflan Hold 的专用 Execute 路径会直接调用 orig_NoteCheck，必须一并经过 Mine helper。
            RelinkOptionalCalls(module, "Monitor.HoldNote", "Execute", 0, "orig_NoteCheck", "__MineNoteCheck");
            RelinkOptionalCalls(module, "Monitor.BreakHoldNote", "Execute", 0, "orig_NoteCheck", "__MineNoteCheck");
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
