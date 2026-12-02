using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace SmartShelfFill.Core
{
    /// <summary>A member of the game the mod relies on: a method or a field.</summary>
    public sealed class ApiRequirement
    {
        private ApiRequirement(Type type, string member, Type[] parameters, Type fieldType, bool isStatic)
        {
            Type = type;
            Member = member;
            Parameters = parameters;
            FieldType = fieldType;
            IsStatic = isStatic;
        }

        public Type Type { get; }

        public string Member { get; }

        /// <summary>Parameter types of the method; null for fields.</summary>
        public Type[] Parameters { get; }

        /// <summary>Type of the field; null for methods.</summary>
        public Type FieldType { get; }

        public bool IsStatic { get; }

        public bool IsField => Parameters == null;

        public static ApiRequirement Method(Type type, string name, params Type[] parameters)
        {
            return new ApiRequirement(type, name, parameters ?? Type.EmptyTypes, null, false);
        }

        public static ApiRequirement Field(Type type, string name, Type fieldType, bool isStatic = false)
        {
            return new ApiRequirement(type, name, null, fieldType, isStatic);
        }

        public override string ToString()
        {
            string owner = Type != null ? Type.Name : "?";
            if (IsField)
                return $"{owner}.{Member} (field of type {FieldType?.Name ?? "?"}{(IsStatic ? ", static" : "")})";
            return $"{owner}.{Member}({string.Join(", ", Parameters.Select(p => p.Name))})";
        }
    }

    /// <summary>
    /// Start-up self-test: does every game member the mod uses still exist?
    /// A game update may remove one. The mod then switches itself off with a clear message
    /// instead of failing later in the middle of the game with a MissingMethodException or similar.
    /// </summary>
    public static class ApiRequirementCheck
    {
        private const BindingFlags Everything =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        /// <summary>Readable list of missing members. Empty = everything is present.</summary>
        public static List<string> FindMissing(IEnumerable<ApiRequirement> requirements)
        {
            var missing = new List<string>();
            if (requirements == null)
                return missing;

            foreach (ApiRequirement requirement in requirements)
            {
                if (requirement == null)
                    continue;
                if (!Exists(requirement))
                    missing.Add(requirement.ToString());
            }

            return missing;
        }

        public static bool Exists(ApiRequirement requirement)
        {
            if (requirement?.Type == null || string.IsNullOrEmpty(requirement.Member))
                return false;

            // Also search base classes (e.g. InteractableObject.m_IsBeingHold), including private members.
            for (Type type = requirement.Type; type != null; type = type.BaseType)
            {
                if (requirement.IsField)
                {
                    FieldInfo fieldInfo = type.GetField(requirement.Member, Everything);
                    if (fieldInfo != null)
                        return fieldInfo.FieldType == requirement.FieldType && fieldInfo.IsStatic == requirement.IsStatic;
                }
                else
                {
                    MethodInfo method = type.GetMethod(requirement.Member, Everything, null, requirement.Parameters, null);
                    if (method != null)
                        return true;
                }
            }

            return false;
        }
    }
}
