using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.Serialization;
using Object = UnityEngine.Object;

/// <summary>
/// Serialized link to the members of an object, e.g. a ScriptableObject or a component of the same prefab (instance or static):
/// - Get: field, property or parameterless method returning the value (e.g. GeneralData.GetLanguage)
/// - Set: field, property or method with one parameter (e.g. GeneralData.UpdateLanguage). Empty = same field/property as Get
/// - Then Call: optional method called after each write, without parameter or with the new value
/// </summary>
[Serializable]
public class UiMemberBinding
{
    public const BindingFlags MemberFlags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    [SerializeField] private Object _target;
    [SerializeField, FormerlySerializedAs("_member")] private string _getter;
    [SerializeField] private string _setter;
    [SerializeField] private string _method;

    [NonSerialized] private MemberInfo _getMember;
    [NonSerialized] private MemberInfo _setMember;
    [NonSerialized] private MethodInfo _thenMethod;
    [NonSerialized] private readonly object[] _oneArgument = new object[1];
    [NonSerialized] private Object _resolvedTarget;
    [NonSerialized] private string _resolvedGetter;
    [NonSerialized] private string _resolvedSetter;
    [NonSerialized] private string _resolvedMethod;

    public Object Target => _target;

    /// <summary>
    /// True when something is bound (read, write or method).
    /// </summary>
    public bool IsValid
    {
        get
        {
            Resolve();

            return _getMember != null || _setMember != null || _thenMethod != null;
        }
    }

    /// <summary>
    /// Type of the value read by Get, null when none (used e.g. to fill a dropdown with enum names).
    /// </summary>
    public Type ValueType
    {
        get
        {
            Resolve();

            return GetValueType(_getMember);
        }
    }

    public UiMemberBinding() {}

    public UiMemberBinding(Object target, string getter, string setter = null, string method = null)
    {
        _target = target;
        _getter = getter;
        _setter = setter;
        _method = method;
    }

    /// <summary>
    /// Reads the value converted to <typeparamref name="T"/> (enums are converted to their index).
    /// </summary>
    public bool TryGet<T>(out T value)
    {
        value = default;

        Resolve();

        object raw;

        switch (_getMember)
        {
            case FieldInfo field:
                raw = field.GetValue(field.IsStatic ? null : _target);
                break;
            case PropertyInfo property:
                raw = property.GetValue(property.GetMethod.IsStatic ? null : _target);
                break;
            case MethodInfo method:
                raw = method.Invoke(method.IsStatic ? null : _target, null);
                break;
            default:
                return false;
        }

        if (raw == null)
        {
            return false;
        }

        // Objects and interfaces (e.g. IUiCollection) are returned as they are
        if (raw is T typed)
        {
            value = typed;
            return true;
        }

        value = (T) Convert.ChangeType(raw, typeof(T));

        return true;
    }

    /// <summary>
    /// Writes the value (converted to the member type), then calls the Then Call method.
    /// </summary>
    public void Set<T>(T value)
    {
        Resolve();

        switch (_setMember)
        {
            case FieldInfo field:
                field.SetValue(field.IsStatic ? null : _target, ConvertTo(value, field.FieldType));
                break;
            case PropertyInfo property:
                property.SetValue(property.SetMethod.IsStatic ? null : _target, ConvertTo(value, property.PropertyType));
                break;
            case MethodInfo method:
                Invoke(method, value);
                break;
        }

        if (_thenMethod != null)
        {
            Invoke(_thenMethod, value);
        }

#if UNITY_EDITOR
        if (!Application.isPlaying && _target)
        {
            UnityEditor.EditorUtility.SetDirty(_target);
        }
#endif
    }

    private void Invoke<T>(MethodInfo method, T value)
    {
        var parameters = method.GetParameters();
        var instance = method.IsStatic ? null : _target;

        if (parameters.Length == 0)
        {
            method.Invoke(instance, null);

            return;
        }

        _oneArgument[0] = ConvertTo(value, parameters[0].ParameterType);
        method.Invoke(instance, _oneArgument);
    }

    private static object ConvertTo(object value, Type type)
    {
        return type.IsEnum ? Enum.ToObject(type, value) : Convert.ChangeType(value, type);
    }

    private static Type GetValueType(MemberInfo member)
    {
        switch (member)
        {
            case FieldInfo field:
                return field.FieldType;
            case PropertyInfo property:
                return property.PropertyType;
            case MethodInfo method:
                return method.ReturnType;
            default:
                return null;
        }
    }

    private void Resolve()
    {
        if (!_target)
        {
            _getMember = null;
            _setMember = null;
            _thenMethod = null;
            _resolvedTarget = null;

            return;
        }

        if (_resolvedTarget == _target && _resolvedGetter == _getter && _resolvedSetter == _setter && _resolvedMethod == _method)
        {
            return;
        }

        _resolvedTarget = _target;
        _resolvedGetter = _getter;
        _resolvedSetter = _setter;
        _resolvedMethod = _method;

        var type = _target.GetType();

        _getMember = FindMember(type, _getter, 0);

        // Empty setter: write into the same field/property as the getter
        _setMember = string.IsNullOrEmpty(_setter)
            ? _getMember is MethodInfo ? null : _getMember
            : FindMember(type, _setter, 1);

        _thenMethod = string.IsNullOrEmpty(_method) ? null : FindMethod(type, _method, -1);

        if (!string.IsNullOrEmpty(_method) && _thenMethod == null)
        {
            Debug.LogWarning($"[UiMemberBinding] Method '{_method}' not found on {type.Name}", _target);
        }
    }

    /// <summary>
    /// Finds a field, a property or a method with <paramref name="parameterCount"/> parameters.
    /// </summary>
    private MemberInfo FindMember(Type type, string name, int parameterCount)
    {
        if (string.IsNullOrEmpty(name))
        {
            return null;
        }

        var field = type.GetField(name, MemberFlags);

        if (field != null)
        {
            return field;
        }

        var property = type.GetProperty(name, MemberFlags);

        if (property != null)
        {
            return property;
        }

        var method = FindMethod(type, name, parameterCount);

        if (method == null)
        {
            Debug.LogWarning($"[UiMemberBinding] Member '{name}' not found on {type.Name}", _target);
        }

        return method;
    }

    /// <summary>
    /// Finds a non generic method by name. <paramref name="parameterCount"/> -1 accepts 0 or 1 parameter.
    /// </summary>
    public static MethodInfo FindMethod(Type type, string name, int parameterCount)
    {
        var methods = type.GetMethods(MemberFlags);

        foreach (var method in methods)
        {
            if (method.Name != name || method.ContainsGenericParameters)
            {
                continue;
            }

            var count = method.GetParameters().Length;

            if (parameterCount < 0 ? count <= 1 : count == parameterCount)
            {
                return method;
            }
        }

        return null;
    }
}
