using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ColorlessOdyssey
{
    /// <summary>
    /// Saves and restores the serialized fields of a mod script. Unity cannot do it, as a bundle knows nothing about the
    /// classes compiled at runtime. It follows the serialization rules of Unity, and fields are matched by name.
    /// Used by the export to write, and by the game to read.
    /// </summary>
    public static class ModValueSerializer
    {
        /// <summary>Writes a reference to a Unity object, null included.</summary>
        public delegate void ReferenceWriter(BinaryWriter writer, Object value);

        /// <summary>Reads what a <see cref="ReferenceWriter"/> wrote.</summary>
        public delegate Object ReferenceReader(BinaryReader reader);

        // Same limit as Unity, which also stops the cycles of the managed references
        private const int MaxDepth = 10;

        private const BindingFlags DeclaredFields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
                                                    | BindingFlags.DeclaredOnly;

        private sealed class WriteContext
        {
            public ReferenceWriter References;
            public Action<Type> OnManagedType;
        }

        private sealed class ReadContext
        {
            public ReferenceReader References;
            public Func<string, Type> ResolveModType;
        }

        /// <param name="target">Script whose fields are saved.</param>
        /// <param name="references">Writes the references to Unity objects.</param>
        /// <param name="onManagedType">Called with the class of each [SerializeReference] value.</param>
        public static byte[] Write(object target, ReferenceWriter references, Action<Type> onManagedType)
        {
            var context = new WriteContext { References = references, OnManagedType = onManagedType };

            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);

            WriteFields(writer, target, context, 0);
            writer.Flush();

            return stream.ToArray();
        }

        /// <param name="target">Script whose fields are restored.</param>
        /// <param name="data">Result of <see cref="Write"/>.</param>
        /// <param name="references">Reads the references to Unity objects.</param>
        /// <param name="resolveModType">Returns the mod class of this full name, null if there is none.</param>
        /// <param name="onlyModFields">Skips the fields of the parent classes which are not declared by the mod.</param>
        public static void Read(object target, byte[] data, ReferenceReader references, Func<string, Type> resolveModType,
            bool onlyModFields = false)
        {
            var context = new ReadContext { References = references, ResolveModType = resolveModType };

            using var stream = new MemoryStream(data);
            using var reader = new BinaryReader(stream);

            ReadFields(reader, target, context, onlyModFields ? target.GetType().Assembly : null);
        }

        /// <summary>The Unity structs (Vector3, Rect...) are saved with all their fields, the other types with the serialized ones.</summary>
        private static bool IsUnityStruct(Type type)
        {
            return type.IsValueType && type.Namespace != null && type.Namespace.StartsWith("UnityEngine", StringComparison.Ordinal);
        }

        private static bool IsSystemType(Type type)
        {
            return type.Namespace != null && (type.Namespace == "System" || type.Namespace.StartsWith("System.", StringComparison.Ordinal));
        }

        private static bool IsList(Type type)
        {
            return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>);
        }

        private static bool IsSupported(Type type, bool isCollectionElement)
        {
            if (type.IsPrimitive || type.IsEnum || type == typeof(string) || typeof(Object).IsAssignableFrom(type))
            {
                return true;
            }

            if (type.IsArray)
            {
                return !isCollectionElement && type.GetArrayRank() == 1 && IsSupported(type.GetElementType(), true);
            }

            if (IsList(type))
            {
                return !isCollectionElement && IsSupported(type.GetGenericArguments()[0], true);
            }

            if (type == typeof(AnimationCurve) || type == typeof(Gradient) || IsUnityStruct(type))
            {
                return true;
            }

            return !type.IsAbstract && !type.IsInterface && !typeof(Delegate).IsAssignableFrom(type) && !IsSystemType(type)
                   && type.IsSerializable;
        }

        /// <summary>Returns the serialized fields of a type and of its parents, with a key unique among them.</summary>
        private static List<(string Key, FieldInfo Field, bool IsManaged)> GetFields(Type type)
        {
            var fields = new List<(string, FieldInfo, bool)>();
            var isUnityStruct = IsUnityStruct(type);

            for (var current = type; current != null; current = current.BaseType)
            {
                if (current == typeof(object) || current == typeof(ValueType) || current == typeof(MonoBehaviour)
                    || current == typeof(ScriptableObject) || IsSystemType(current))
                {
                    break;
                }

                foreach (var field in current.GetFields(DeclaredFields))
                {
                    var isManaged = field.IsDefined(typeof(SerializeReference), false);

                    if (!isUnityStruct)
                    {
                        if (field.IsInitOnly || field.IsNotSerialized
                            || (!field.IsPublic && !isManaged && !field.IsDefined(typeof(SerializeField), false)))
                        {
                            continue;
                        }
                    }

                    if (!isManaged && !IsSupported(field.FieldType, false))
                    {
                        continue;
                    }

                    fields.Add(($"{current.Name}.{field.Name}", field, isManaged));
                }
            }

            return fields;
        }

        private static void WriteFields(BinaryWriter writer, object target, WriteContext context, int depth)
        {
            if (target is ISerializationCallbackReceiver receiver)
            {
                receiver.OnBeforeSerialize();
            }

            var fields = GetFields(target.GetType());

            writer.Write(fields.Count);

            foreach (var (key, field, isManaged) in fields)
            {
                using var stream = new MemoryStream();
                using var fieldWriter = new BinaryWriter(stream);

                WriteValue(fieldWriter, field.GetValue(target), field.FieldType, isManaged, context, depth + 1);
                fieldWriter.Flush();

                // The size allows to skip a field that no longer exists
                writer.Write(key);
                writer.Write((int)stream.Length);
                writer.Write(stream.ToArray());
            }
        }

        private static void ReadFields(BinaryReader reader, object target, ReadContext context, Assembly onlyFieldsOf = null)
        {
            var fields = GetFields(target.GetType());
            var count = reader.ReadInt32();

            for (var i = 0; i < count; i++)
            {
                var key = reader.ReadString();
                var size = reader.ReadInt32();
                var end = reader.BaseStream.Position + size;

                foreach (var (fieldKey, field, isManaged) in fields)
                {
                    if (fieldKey != key || (onlyFieldsOf != null && field.DeclaringType!.Assembly != onlyFieldsOf))
                    {
                        continue;
                    }

                    try
                    {
                        using var stream = new MemoryStream(reader.ReadBytes(size));
                        using var fieldReader = new BinaryReader(stream);

                        field.SetValue(target, ReadValue(fieldReader, field.FieldType, isManaged, field.GetValue(target), context));
                    }
                    catch (Exception exception)
                    {
                        Debug.LogWarning($"[ModValueSerializer] {target.GetType().Name}.{field.Name} cannot be restored: {exception.Message}");
                    }

                    break;
                }

                // Unknown or skipped field
                reader.BaseStream.Position = end;
            }

            if (target is ISerializationCallbackReceiver receiver)
            {
                receiver.OnAfterDeserialize();
            }
        }

        private static void WriteValue(BinaryWriter writer, object value, Type type, bool isManaged, WriteContext context, int depth)
        {
            if (type.IsArray || IsList(type))
            {
                var list = (IList)value;
                var elementType = type.IsArray ? type.GetElementType() : type.GetGenericArguments()[0];

                writer.Write(list?.Count ?? 0);

                if (list == null)
                {
                    return;
                }

                foreach (var element in list)
                {
                    WriteValue(writer, element, elementType, isManaged, context, depth);
                }
            }
            else if (isManaged)
            {
                if (value == null || depth > MaxDepth)
                {
                    writer.Write(string.Empty);

                    return;
                }

                context.OnManagedType?.Invoke(value.GetType());
                writer.Write(value.GetType().FullName!);
                WriteFields(writer, value, context, depth);
            }
            else if (type.IsEnum)
            {
                writer.Write(Convert.ToInt64(value));
            }
            else if (type.IsPrimitive)
            {
                // "R" keeps the full precision of the floating point values
                var format = value is float || value is double ? "R" : null;

                writer.Write(value is IFormattable formattable
                    ? formattable.ToString(format, System.Globalization.CultureInfo.InvariantCulture)
                    : value.ToString());
            }
            else if (type == typeof(string))
            {
                writer.Write((string)value ?? string.Empty);
            }
            else if (typeof(Object).IsAssignableFrom(type))
            {
                context.References(writer, (Object)value);
            }
            else if (type == typeof(LayerMask))
            {
                writer.Write(((LayerMask)value).value);
            }
            else if (type == typeof(AnimationCurve))
            {
                WriteCurve(writer, (AnimationCurve)value);
            }
            else if (type == typeof(Gradient))
            {
                WriteGradient(writer, (Gradient)value);
            }
            else
            {
                var hasValue = value != null && depth <= MaxDepth;

                writer.Write(hasValue);

                if (hasValue)
                {
                    WriteFields(writer, value, context, depth);
                }
            }
        }

        private static object ReadValue(BinaryReader reader, Type type, bool isManaged, object current, ReadContext context)
        {
            if (type.IsArray || IsList(type))
            {
                var elementType = type.IsArray ? type.GetElementType() : type.GetGenericArguments()[0];
                var count = reader.ReadInt32();
                var list = type.IsArray ? Array.CreateInstance(elementType, count) : (IList)Activator.CreateInstance(type);

                for (var i = 0; i < count; i++)
                {
                    var element = ReadValue(reader, elementType, isManaged, null, context);

                    if (type.IsArray)
                    {
                        list[i] = element;
                    }
                    else
                    {
                        list.Add(element);
                    }
                }

                return list;
            }

            if (isManaged)
            {
                return ReadManagedValue(reader, type, context);
            }

            if (type.IsEnum)
            {
                return Enum.ToObject(type, reader.ReadInt64());
            }

            if (type.IsPrimitive)
            {
                return Convert.ChangeType(reader.ReadString(), type, System.Globalization.CultureInfo.InvariantCulture);
            }

            if (type == typeof(string))
            {
                return reader.ReadString();
            }

            if (typeof(Object).IsAssignableFrom(type))
            {
                var reference = context.References(reader);

                return reference && type.IsInstanceOfType(reference) ? reference : null;
            }

            if (type == typeof(LayerMask))
            {
                return (LayerMask)reader.ReadInt32();
            }

            if (type == typeof(AnimationCurve))
            {
                return ReadCurve(reader);
            }

            if (type == typeof(Gradient))
            {
                return ReadGradient(reader);
            }

            if (!reader.ReadBoolean())
            {
                return type.IsValueType ? Activator.CreateInstance(type) : null;
            }

            var value = current ?? CreateInstance(type);

            ReadFields(reader, value, context);

            return value;
        }

        private static object ReadManagedValue(BinaryReader reader, Type fieldType, ReadContext context)
        {
            var typeName = reader.ReadString();

            if (typeName.Length == 0)
            {
                return null;
            }

            var type = context.ResolveModType?.Invoke(typeName) ?? FindGameType(typeName);

            // Same restrictions as the fields, so the data cannot create any object
            if (type == null || !fieldType.IsAssignableFrom(type) || type.IsAbstract || !type.IsSerializable
                || IsSystemType(type) || typeof(Object).IsAssignableFrom(type))
            {
                throw new SerializationException($"'{typeName}' cannot be created for a {fieldType.Name}");
            }

            var value = CreateInstance(type);

            ReadFields(reader, value, context);

            return value;
        }

        private static Type FindGameType(string typeName)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                // The previous versions of the mods have no location, they must not be used
                if (assembly.IsDynamic || string.IsNullOrEmpty(assembly.Location))
                {
                    continue;
                }

                var type = assembly.GetType(typeName);

                if (type != null)
                {
                    return type;
                }
            }

            return null;
        }

        private static object CreateInstance(Type type)
        {
            if (type.IsValueType || type.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null, Type.EmptyTypes, null) != null)
            {
                return Activator.CreateInstance(type, true);
            }

            return FormatterServices.GetUninitializedObject(type);
        }

        private static void WriteCurve(BinaryWriter writer, AnimationCurve curve)
        {
            var keys = curve?.keys ?? Array.Empty<Keyframe>();

            writer.Write((int)(curve?.preWrapMode ?? WrapMode.Default));
            writer.Write((int)(curve?.postWrapMode ?? WrapMode.Default));
            writer.Write(keys.Length);

            foreach (var key in keys)
            {
                writer.Write(key.time);
                writer.Write(key.value);
                writer.Write(key.inTangent);
                writer.Write(key.outTangent);
                writer.Write(key.inWeight);
                writer.Write(key.outWeight);
                writer.Write((int)key.weightedMode);
            }
        }

        private static AnimationCurve ReadCurve(BinaryReader reader)
        {
            var preWrapMode = (WrapMode)reader.ReadInt32();
            var postWrapMode = (WrapMode)reader.ReadInt32();
            var keys = new Keyframe[reader.ReadInt32()];

            for (var i = 0; i < keys.Length; i++)
            {
                keys[i] = new Keyframe(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(),
                    reader.ReadSingle(), reader.ReadSingle()) { weightedMode = (WeightedMode)reader.ReadInt32() };
            }

            return new AnimationCurve(keys) { preWrapMode = preWrapMode, postWrapMode = postWrapMode };
        }

        private static void WriteGradient(BinaryWriter writer, Gradient gradient)
        {
            gradient ??= new Gradient();

            writer.Write((int)gradient.mode);
            writer.Write(gradient.colorKeys.Length);

            foreach (var key in gradient.colorKeys)
            {
                writer.Write(key.color.r);
                writer.Write(key.color.g);
                writer.Write(key.color.b);
                writer.Write(key.color.a);
                writer.Write(key.time);
            }

            writer.Write(gradient.alphaKeys.Length);

            foreach (var key in gradient.alphaKeys)
            {
                writer.Write(key.alpha);
                writer.Write(key.time);
            }
        }

        private static Gradient ReadGradient(BinaryReader reader)
        {
            var mode = (GradientMode)reader.ReadInt32();
            var colorKeys = new GradientColorKey[reader.ReadInt32()];

            for (var i = 0; i < colorKeys.Length; i++)
            {
                var color = new Color(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

                colorKeys[i] = new GradientColorKey(color, reader.ReadSingle());
            }

            var alphaKeys = new GradientAlphaKey[reader.ReadInt32()];

            for (var i = 0; i < alphaKeys.Length; i++)
            {
                alphaKeys[i] = new GradientAlphaKey(reader.ReadSingle(), reader.ReadSingle());
            }

            var gradient = new Gradient { mode = mode };

            gradient.SetKeys(colorKeys, alphaKeys);

            return gradient;
        }
    }
}
