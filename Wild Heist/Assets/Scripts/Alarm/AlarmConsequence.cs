using System;

[Serializable]
public abstract class AlarmConsequence
{
    public abstract void Apply(AlarmSystem alarmSystem);
}

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class AlarmConsequenceNameAttribute : Attribute
{
    public string Name { get; }

    public AlarmConsequenceNameAttribute(string name)
    {
        Name = name;
    }
}
