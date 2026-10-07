using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

[CustomPropertyDrawer(typeof(SubclassSelectorAttribute))]
public class SubclassSelectorDrawer : PropertyDrawer
{
    private const string NoneLabel = "None";

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        if (property.propertyType != SerializedPropertyType.ManagedReference)
        {
            EditorGUI.LabelField(position, label.text, $"{nameof(SubclassSelectorAttribute)} requires [SerializeReference].");
            return;
        }

        EditorGUI.BeginProperty(position, label, property);

        float lineHeight = EditorGUIUtility.singleLineHeight;
        Rect buttonRect = new Rect(
            position.x + EditorGUIUtility.labelWidth,
            position.y,
            position.width - EditorGUIUtility.labelWidth,
            lineHeight);

        object currentValue = property.managedReferenceValue;
        string currentName = currentValue != null ? GetDisplayName(currentValue.GetType()) : NoneLabel;

        // Desenhado antes do PropertyField: o foldout ocupa a linha inteira e consumiria o clique.
        if (EditorGUI.DropdownButton(buttonRect, new GUIContent(currentName), FocusType.Keyboard))
            ShowTypeMenu(property, currentValue?.GetType());

        EditorGUI.PropertyField(position, property, label, true);
        EditorGUI.EndProperty();
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        return EditorGUI.GetPropertyHeight(property, label, true);
    }

    private void ShowTypeMenu(SerializedProperty property, Type currentType)
    {
        SerializedObject serializedObject = property.serializedObject;
        string propertyPath = property.propertyPath;
        GenericMenu menu = new GenericMenu();

        menu.AddItem(new GUIContent(NoneLabel), currentType == null, () => SetValue(serializedObject, propertyPath, null));

        foreach (Type type in GetAssignableTypes(ResolveBaseType()))
        {
            Type captured = type;
            menu.AddItem(
                new GUIContent(GetDisplayName(type)),
                type == currentType,
                () => SetValue(serializedObject, propertyPath, Activator.CreateInstance(captured)));
        }

        menu.ShowAsContext();
    }

    private static void SetValue(SerializedObject serializedObject, string propertyPath, object value)
    {
        serializedObject.Update();
        SerializedProperty property = serializedObject.FindProperty(propertyPath);
        if (property == null)
            return;

        property.managedReferenceValue = value;
        property.isExpanded = value != null;
        serializedObject.ApplyModifiedProperties();
    }

    private Type ResolveBaseType()
    {
        Type fieldType = fieldInfo.FieldType;

        if (fieldType.IsArray)
            return fieldType.GetElementType();

        if (fieldType.IsGenericType && fieldType.GetGenericTypeDefinition() == typeof(List<>))
            return fieldType.GetGenericArguments()[0];

        return fieldType;
    }

    private static IEnumerable<Type> GetAssignableTypes(Type baseType)
    {
        List<Type> types = new List<Type>();

        if (IsInstantiable(baseType))
            types.Add(baseType);

        foreach (Type type in TypeCache.GetTypesDerivedFrom(baseType))
        {
            if (IsInstantiable(type))
                types.Add(type);
        }

        types.Sort((a, b) => string.CompareOrdinal(GetDisplayName(a), GetDisplayName(b)));
        return types;
    }

    private static bool IsInstantiable(Type type)
    {
        return !type.IsAbstract
            && !type.IsGenericTypeDefinition
            && !typeof(UnityEngine.Object).IsAssignableFrom(type)
            && type.GetConstructor(Type.EmptyTypes) != null;
    }

    private static string GetDisplayName(Type type)
    {
        AlarmConsequenceNameAttribute nameAttribute = type.GetCustomAttribute<AlarmConsequenceNameAttribute>();
        return nameAttribute != null ? nameAttribute.Name : ObjectNames.NicifyVariableName(type.Name);
    }
}
