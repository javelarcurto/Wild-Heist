using UnityEngine;

/// <summary>
/// Ordem das falas de um NPC: todas as chaves em ordem uma vez; depois comum aleatória, chave 1,
/// comum aleatória, chave 2, ... em loop.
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

    private Progress current = Start;
    private Progress beforeLast = Start;
    private bool canUndo;

    public bool TryNext(NpcDialogueInfo info, out string line)
    {
        line = null;

        if (info == null || !info.HasAnyLine)
        {
            Debug.LogError($"[{nameof(NpcDialogueSequence)}] '{(info != null ? info.name : "null")}' has no crucial or common lines.");
            return false;
        }

        beforeLast = current;
        canUndo = true;
        line = Advance(info);
        return true;
    }

    public void UndoLast()
    {
        if (!canUndo)
            return;

        current = beforeLast;
        canUndo = false;
    }

    public void ConfirmLast()
    {
        canUndo = false;
    }

    public void ResetProgress()
    {
        current = Start;
        beforeLast = Start;
        canUndo = false;
    }

    private string Advance(NpcDialogueInfo info)
    {
        int crucialCount = info.CrucialCount;
        int commonCount = info.CommonCount;

        if (current.IntroIndex < crucialCount)
            return info.GetCrucial(current.IntroIndex++);

        if (crucialCount == 0)
            return NextCommon(info, commonCount);

        if (commonCount > 0 && current.CommonIsNext)
        {
            current.CommonIsNext = false;
            return NextCommon(info, commonCount);
        }

        current.LoopCrucialIndex %= crucialCount;
        string line = info.GetCrucial(current.LoopCrucialIndex);
        current.LoopCrucialIndex = (current.LoopCrucialIndex + 1) % crucialCount;
        current.CommonIsNext = true;
        return line;
    }

    private string NextCommon(NpcDialogueInfo info, int commonCount)
    {
        int index = Random.Range(0, commonCount);
        if (commonCount > 1 && index == current.LastCommonIndex)
            index = (index + 1 + Random.Range(0, commonCount - 1)) % commonCount;

        current.LastCommonIndex = index;
        return info.GetCommon(index);
    }
}
