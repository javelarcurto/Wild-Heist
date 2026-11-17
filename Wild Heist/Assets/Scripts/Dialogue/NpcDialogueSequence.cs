using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ordem das falas de um NPC: todas as chaves em ordem uma vez; depois comum aleatória, chave 1,
/// comum aleatória, chave 2, ... em loop.
/// Suporta branches independentes por disfarce e preserva a sequência padrão.
/// </summary>
public class NpcDialogueSequence
{
    private struct Progress
    {
        public int IntroIndex;
        public int LoopCrucialIndex;
        public bool CommonIsNext;
        public int LastCommonIndex;
    }

    private static readonly Progress Start = new Progress
    {
        IntroIndex = 0,
        LoopCrucialIndex = 0,
        CommonIsNext = true,
        LastCommonIndex = -1
    };

    private Progress defaultCurrent = Start;
    private Progress defaultBeforeLast = Start;

    private readonly Dictionary<int, Progress> branchCurrent = new Dictionary<int, Progress>();
    private readonly Dictionary<int, Progress> branchBeforeLast = new Dictionary<int, Progress>();

    private int lastDisguiseIdUsed;
    private bool canUndo;

    public bool TryNext(NpcDialogueInfo info, out string line) => TryNext(info, 0, out line);

    public bool TryNext(NpcDialogueInfo info, int disguiseId, out string line)
    {
        line = null;

        if (info == null)
        {
            Debug.LogError($"[{nameof(NpcDialogueSequence)}] Info is null.");
            return false;
        }

        lastDisguiseIdUsed = disguiseId;

        // 1. Se houver branch específico para o disfarce ativo:
        if (info.TryGetBranch(disguiseId, out DisguiseDialogueBranch branch))
        {
            if (!branchCurrent.TryGetValue(disguiseId, out Progress prog))
                prog = Start;

            branchBeforeLast[disguiseId] = prog;
            canUndo = true;
            line = AdvanceBranch(branch, ref prog);
            branchCurrent[disguiseId] = prog;
            return true;
        }

        // 2. Se estiver sem disfarce (disguiseId == 0) e houver falas específicas para sem disfarce:
        if (disguiseId == 0 && info.UndisguisedCount > 0)
        {
            canUndo = false;
            line = info.GetUndisguised(Random.Range(0, info.UndisguisedCount));
            return true;
        }

        // 3. Fallback: sequência padrão existente (preserva 100% dos diálogos atuais)
        if (!info.HasAnyLine)
        {
            Debug.LogError($"[{nameof(NpcDialogueSequence)}] '{info.name}' has no crucial or common lines.");
            return false;
        }

        defaultBeforeLast = defaultCurrent;
        canUndo = true;
        line = AdvanceDefault(info);
        return true;
    }

    public void UndoLast()
    {
        if (!canUndo)
            return;

        if (branchBeforeLast.TryGetValue(lastDisguiseIdUsed, out Progress prog))
        {
            branchCurrent[lastDisguiseIdUsed] = prog;
        }
        else
        {
            defaultCurrent = defaultBeforeLast;
        }

        canUndo = false;
    }

    public void ConfirmLast()
    {
        canUndo = false;
    }

    private string AdvanceDefault(NpcDialogueInfo info)
    {
        int crucialCount = info.CrucialCount;
        int commonCount = info.CommonCount;

        if (defaultCurrent.IntroIndex < crucialCount)
            return info.GetCrucial(defaultCurrent.IntroIndex++);

        if (crucialCount == 0)
            return NextCommon(info, commonCount, ref defaultCurrent);

        if (commonCount > 0 && defaultCurrent.CommonIsNext)
        {
            defaultCurrent.CommonIsNext = false;
            return NextCommon(info, commonCount, ref defaultCurrent);
        }

        defaultCurrent.LoopCrucialIndex %= crucialCount;
        string line = info.GetCrucial(defaultCurrent.LoopCrucialIndex);
        defaultCurrent.LoopCrucialIndex = (defaultCurrent.LoopCrucialIndex + 1) % crucialCount;
        defaultCurrent.CommonIsNext = true;
        return line;
    }

    private string AdvanceBranch(DisguiseDialogueBranch branch, ref Progress prog)
    {
        int crucialCount = branch.CrucialCount;
        int commonCount = branch.CommonCount;

        if (prog.IntroIndex < crucialCount)
            return branch.GetCrucial(prog.IntroIndex++);

        if (crucialCount == 0)
            return NextBranchCommon(branch, commonCount, ref prog);

        if (commonCount > 0 && prog.CommonIsNext)
        {
            prog.CommonIsNext = false;
            return NextBranchCommon(branch, commonCount, ref prog);
        }

        prog.LoopCrucialIndex %= crucialCount;
        string line = branch.GetCrucial(prog.LoopCrucialIndex);
        prog.LoopCrucialIndex = (prog.LoopCrucialIndex + 1) % crucialCount;
        prog.CommonIsNext = true;
        return line;
    }

    private string NextCommon(NpcDialogueInfo info, int commonCount, ref Progress prog)
    {
        int index = Random.Range(0, commonCount);
        if (commonCount > 1 && index == prog.LastCommonIndex)
            index = (index + 1 + Random.Range(0, commonCount - 1)) % commonCount;

        prog.LastCommonIndex = index;
        return info.GetCommon(index);
    }

    private string NextBranchCommon(DisguiseDialogueBranch branch, int commonCount, ref Progress prog)
    {
        int index = Random.Range(0, commonCount);
        if (commonCount > 1 && index == prog.LastCommonIndex)
            index = (index + 1 + Random.Range(0, commonCount - 1)) % commonCount;

        prog.LastCommonIndex = index;
        return branch.GetCommon(index);
    }
}
