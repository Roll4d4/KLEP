using System;
using System.Collections.Generic;
using Roll4d4.Klep.Core;
using UnityEngine;

namespace Roll4d4.Klep.Unity
{
    /// <summary>
    /// Reusable Unity authoring data for a stable Key definition. This asset is
    /// never mutable Neuron state; CompileDefinition creates a pure Core value.
    /// </summary>
    [CreateAssetMenu(fileName = "NewKLEPKey", menuName = "KLEP/Key")]
    public sealed class KLEPKeyAsset : ScriptableObject
    {
        [SerializeField, HideInInspector]
        [Tooltip("Permanent identity. Display-name changes do not affect Lock matching.")]
        private string stableId = string.Empty;

        [SerializeField]
        private string displayName = string.Empty;

        [SerializeField]
        [TextArea]
        private string description = string.Empty;

        [SerializeField]
        [Tooltip("Local Keys belong to one Neuron. Global Keys require an explicit shared store.")]
        private KLEPKeyScope scope = KLEPKeyScope.Local;

        [SerializeField]
        private KLEPKeyLifetime defaultLifetime = KLEPKeyLifetime.OneCycle;

        [SerializeField]
        [Tooltip("Preserved authored data. Core scoring does not use it yet.")]
        private float baseAttractiveness = 0f;

        [SerializeField]
        private List<KLEPKeyFieldSpec> defaultPayload = new List<KLEPKeyFieldSpec>();

        public string StableId => stableId;
        public string DisplayName => displayName;
        public KLEPKeyScope Scope => scope;
        public KLEPKeyLifetime DefaultLifetime => defaultLifetime;

        public KLEPKeyDefinition CompileDefinition()
        {
            if (string.IsNullOrWhiteSpace(stableId))
            {
                throw new InvalidOperationException(
                    $"KLEP Key asset '{name}' has no stable ID. Reimport the asset so the " +
                    "KLEP Editor identity processor can assign its asset GUID.");
            }

            var fields = new List<KeyValuePair<string, KLEPKeyValue>>();
            if (defaultPayload != null)
            {
                for (int index = 0; index < defaultPayload.Count; index++)
                {
                    KLEPKeyFieldSpec field = defaultPayload[index];
                    if (field == null)
                    {
                        throw new InvalidOperationException(
                            $"KLEP Key asset '{name}' has a null payload field at index {index}.");
                    }

                    fields.Add(field.Compile(name, index));
                }
            }

            try
            {
                return new KLEPKeyDefinition(
                    new KLEPKeyId(stableId),
                    displayName,
                    description,
                    scope,
                    defaultLifetime,
                    baseAttractiveness,
                    new KLEPKeyPayload(fields));
            }
            catch (Exception exception) when (
                exception is ArgumentException || exception is InvalidOperationException)
            {
                throw new InvalidOperationException(
                    $"KLEP Key asset '{name}' could not compile: {exception.Message}", exception);
            }
        }

        private void Reset()
        {
            if (string.IsNullOrWhiteSpace(displayName))
            {
                displayName = name;
            }
        }
    }

    public enum KLEPKeyFieldType
    {
        Boolean,
        Integer,
        Number,
        Text
    }

    [Serializable]
    public sealed class KLEPKeyFieldSpec
    {
        [SerializeField]
        private string fieldName = string.Empty;

        [SerializeField]
        private KLEPKeyFieldType fieldType = KLEPKeyFieldType.Boolean;

        [SerializeField]
        private bool booleanValue = false;

        [SerializeField]
        private long integerValue = 0L;

        [SerializeField]
        private double numberValue = 0d;

        [SerializeField]
        private string textValue = string.Empty;

        public string FieldName => fieldName;
        public KLEPKeyFieldType FieldType => fieldType;

        internal KeyValuePair<string, KLEPKeyValue> Compile(string assetName, int index)
        {
            if (string.IsNullOrWhiteSpace(fieldName))
            {
                throw new InvalidOperationException(
                    $"KLEP Key asset '{assetName}' has an empty payload field at index {index}.");
            }

            KLEPKeyValue value;
            switch (fieldType)
            {
                case KLEPKeyFieldType.Boolean:
                    value = KLEPKeyValue.FromBoolean(booleanValue);
                    break;
                case KLEPKeyFieldType.Integer:
                    value = KLEPKeyValue.FromInteger(integerValue);
                    break;
                case KLEPKeyFieldType.Number:
                    value = KLEPKeyValue.FromNumber(numberValue);
                    break;
                case KLEPKeyFieldType.Text:
                    value = KLEPKeyValue.FromText(textValue);
                    break;
                default:
                    throw new InvalidOperationException(
                        $"KLEP Key asset '{assetName}' has an unsupported payload type " +
                        $"at index {index}: {fieldType}.");
            }

            return new KeyValuePair<string, KLEPKeyValue>(fieldName, value);
        }
    }
}
