using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Draws a <see cref="UiMemberBinding"/> on four lines: the ScriptableObject, the member read (Get),
/// the member written (Set) and the optional method called after each write (Then Call).
/// Fields, properties and methods (instance or static) are filtered with the <see cref="UiBindingTypeAttribute"/> of the field.
/// </summary>
[CustomPropertyDrawer(typeof(UiMemberBinding))]
public class UiMemberBindingDrawer : PropertyDrawer
{
    private const string NoneOption = "None";
    private const string SameAsGetOption = "Same as Get";
    private const float Spacing = 2f;
    private const int LineCount = 4;

    private static readonly GUIContent GetContent = new ("Get", "Field, property or parameterless method returning the value");
    private static readonly GUIContent SetContent = new ("Set", "Field, property or method with one parameter receiving the new value. 'Same as Get' writes into the Get field/property");
    private static readonly GUIContent ThenContent = new ("Then Call", "Optional method called after each change, without parameter or with the new value");
    private static readonly MemberOptions EmptyOptions = new (new List<string> { NoneOption }, new List<string> { NoneOption });
    private static readonly Dictionary<(Type, Type, int), MemberOptions> Cache = new ();

    private enum Kind
    {
        Get,
        Set,
        Then
    }

    private class MemberOptions
    {
        public readonly string[] Names;
        public readonly GUIContent[] Labels;

        public MemberOptions(List<string> names, List<string> labels)
        {
            Names = names.ToArray();
            Labels = new GUIContent[labels.Count];

            for (var i = 0; i < labels.Count; i++)
            {
                Labels[i] = new GUIContent(labels[i]);
            }
        }
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        return EditorGUIUtility.singleLineHeight * LineCount + Spacing * (LineCount - 1);
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);

        var valueType = GetValueType();
        var targetProperty = property.FindPropertyRelative("_target");
        var getterProperty = property.FindPropertyRelative("_getter");
        var setterProperty = property.FindPropertyRelative("_setter");
        var methodProperty = property.FindPropertyRelative("_method");
        var line = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);

        // Line 1: source ScriptableObject
        EditorGUI.BeginChangeCheck();

        var target = EditorGUI.ObjectField(line, label, targetProperty.objectReferenceValue, typeof(UnityEngine.Object), true);

        if (EditorGUI.EndChangeCheck())
        {
            targetProperty.objectReferenceValue = target;
            getterProperty.stringValue = string.Empty;
            setterProperty.stringValue = string.Empty;
            methodProperty.stringValue = string.Empty;
        }

        target = targetProperty.objectReferenceValue;

        var targetType = target ? target.GetType() : null;

        EditorGUI.indentLevel++;

        using (new EditorGUI.DisabledScope(!target))
        {
            line.y += line.height + Spacing;
            DrawPopup(line, GetContent, getterProperty, GetOptions(targetType, valueType, Kind.Get));

            line.y += line.height + Spacing;
            DrawPopup(line, SetContent, setterProperty, GetOptions(targetType, valueType, Kind.Set));

            line.y += line.height + Spacing;
            DrawPopup(line, ThenContent, methodProperty, GetOptions(targetType, valueType, Kind.Then));
        }

        EditorGUI.indentLevel--;
        EditorGUI.EndProperty();
    }

    private Type GetValueType()
    {
        var attribute = fieldInfo != null ? fieldInfo.GetCustomAttribute<UiBindingTypeAttribute>() : null;

        return attribute != null ? attribute.ValueType : typeof(float);
    }

    private static void DrawPopup(Rect rect, GUIContent label, SerializedProperty property, MemberOptions options)
    {
        var current = property.stringValue;
        var index = 0;

        for (var i = 1; i < options.Names.Length; i++)
        {
            if (options.Names[i] == current)
            {
                index = i;
                break;
            }
        }

        var newIndex = EditorGUI.Popup(rect, label, index, options.Labels);

        if (newIndex != index)
        {
            property.stringValue = newIndex == 0 ? string.Empty : options.Names[newIndex];
        }
    }

    /// <summary>
    /// Members of <paramref name="type"/> usable for <paramref name="kind"/>. Cached once per (type, value type, kind).
    /// </summary>
    private static MemberOptions GetOptions(Type type, Type valueType, Kind kind)
    {
        if (type == null)
        {
            return EmptyOptions;
        }

        var key = (type, valueType, (int) kind);

        if (Cache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var names = new List<string> { kind == Kind.Set ? string.Empty : NoneOption };
        var labels = new List<string> { kind == Kind.Set ? SameAsGetOption : NoneOption };
        const BindingFlags flags = UiMemberBinding.MemberFlags | BindingFlags.DeclaredOnly;

        for (var current = type; current != null && !IsUnityType(current); current = current.BaseType)
        {
            if (kind != Kind.Then)
            {
                foreach (var field in current.GetFields(flags))
                {
                    if (field.Name.Contains("<") || kind == Kind.Set && (field.IsInitOnly || field.IsLiteral) || !IsCompatible(field.FieldType, valueType))
                    {
                        continue;
                    }

                    AddOption(names, labels, field.Name, Prefix(field.IsStatic) + field.Name);
                }

                foreach (var property in current.GetProperties(flags))
                {
                    var accessor = kind == Kind.Get ? property.GetMethod : property.SetMethod;

                    if (accessor == null || property.GetIndexParameters().Length > 0 || !IsCompatible(property.PropertyType, valueType))
                    {
                        continue;
                    }

                    AddOption(names, labels, property.Name, Prefix(accessor.IsStatic) + property.Name);
                }
            }

            foreach (var method in current.GetMethods(flags))
            {
                if (method.IsSpecialName || method.ContainsGenericParameters || method.Name.Contains("<"))
                {
                    continue;
                }

                var parameters = method.GetParameters();

                if (!IsMethodCompatible(method, parameters, valueType, kind))
                {
                    continue;
                }

                var parameterLabel = parameters.Length == 1 ? parameters[0].ParameterType.Name : string.Empty;

                AddOption(names, labels, method.Name, $"{Prefix(method.IsStatic)}{method.Name}({parameterLabel})");
            }
        }

        cached = new MemberOptions(names, labels);
        Cache[key] = cached;

        return cached;
    }

    private static bool IsMethodCompatible(MethodInfo method, ParameterInfo[] parameters, Type valueType, Kind kind)
    {
        switch (kind)
        {
            case Kind.Get:
                return parameters.Length == 0 && IsCompatible(method.ReturnType, valueType);
            case Kind.Set:
                return parameters.Length == 1 && IsCompatible(parameters[0].ParameterType, valueType);
            default:
                return parameters.Length == 0 || parameters.Length == 1 && IsCompatible(parameters[0].ParameterType, valueType);
        }
    }

    private static void AddOption(List<string> names, List<string> labels, string name, string label)
    {
        // Overloads and overridden members are listed once (the runtime resolves by name)
        if (names.Contains(name))
        {
            return;
        }

        names.Add(name);
        labels.Add(label);
    }

    private static string Prefix(bool isStatic)
    {
        return isStatic ? "static " : string.Empty;
    }

    private static bool IsUnityType(Type type)
    {
        return type.Namespace != null && type.Namespace.StartsWith("UnityEngine");
    }

    private static bool IsCompatible(Type memberType, Type valueType)
    {
        if (valueType == typeof(float))
        {
            return memberType == typeof(float) || memberType == typeof(int) || memberType == typeof(double);
        }

        if (valueType == typeof(int))
        {
            return memberType == typeof(int) || memberType.IsEnum;
        }

        // Interfaces (e.g. IUiCollection): any member returning an implementation
        if (valueType.IsInterface)
        {
            return valueType.IsAssignableFrom(memberType);
        }

        return memberType == valueType;
    }
}
