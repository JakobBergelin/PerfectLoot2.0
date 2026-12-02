using Enemies;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(EnemyDefinition), true)]
public class EnemyDefinitionEditor : IconPreviewEditor
{
    protected override Sprite Icon => ((EnemyDefinition)target).Icon;
    protected override string PreviewTitle => ((EnemyDefinition)target).DisplayName;
}
