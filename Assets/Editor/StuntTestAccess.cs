using System;
using System.Reflection;

// Editor checks follow state moved out of the round manager into its event component.
public static class StuntTestAccess
{
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
    static (object owner, MemberInfo member) Find(StuntManager game, string name)
    {
        foreach (object owner in new object[] { game, game.Event })
            for (Type type = owner.GetType(); type != null; type = type.BaseType)
            {
                MemberInfo member = (MemberInfo)type.GetField(name, Flags) ?? type.GetProperty(name, Flags) ?? (MemberInfo)type.GetMethod(name, Flags);
                if (member != null) return (owner, member);
            }
        throw new MissingMemberException("Stunt state: " + name);
    }
    public static object Get(StuntManager game, string name)
    {
        var (owner, member) = Find(game, name);
        return member is FieldInfo field ? field.GetValue(owner) : ((PropertyInfo)member).GetValue(owner);
    }
    public static void Set(StuntManager game, string name, object value)
    {
        var (owner, member) = Find(game, name);
        if (member is FieldInfo field) field.SetValue(owner, value);
        else ((PropertyInfo)member).SetValue(owner, value);
    }
    public static void Run(StuntManager game, string name, params object[] args)
    {
        var (owner, member) = Find(game, name);
        ((MethodInfo)member).Invoke(owner, args);
    }
}
