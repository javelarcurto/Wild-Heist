[System.Flags]
public enum SuspiciousAction : byte
{
    None = 0,
    Hacking = 1 << 0,
    Climbing = 1 << 1,
    Lockpicking = 1 << 2,
    Carrying = 1 << 3,
    Trespassing = 1 << 4,
    Freeing = 1 << 5,
    Pickpocketing = 1 << 6
}
