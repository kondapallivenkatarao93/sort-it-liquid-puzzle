using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace SortIt.Editor
{
    /// <summary>
    /// Programmatically builds and verifies URP-compatible Shader Graph assets (LiquidShader.shadergraph)
    /// using Unity's ShaderGraph editor internals so the graph serializes cleanly for Unity 6 URP 2D.
    /// </summary>
    public static class ShaderGraphAssetBuilder
    {
        public const string HlslPath = "Assets/ShaderGraph/LiquidShaderFunctions.hlsl";
        public const string ShaderGraphPath = "Assets/ShaderGraph/LiquidShader.shadergraph";
        public const string LiquidMaterialPath = "Assets/Materials/Liquid/LiquidMaterial.mat";
        public const string PourStreamMaterialPath = "Assets/Materials/Liquid/PourStreamMaterial.mat";

        [MenuItem("Sort It/Build Liquid Shader Graph")]
        public static void BuildLiquidShaderGraph()
        {
            AssetDatabase.ImportAsset(HlslPath, ImportAssetOptions.ForceSynchronousImport);
            string hlslGuid = AssetDatabase.AssetPathToGUID(HlslPath);
            if (string.IsNullOrEmpty(hlslGuid))
            {
                Debug.LogError($"[ShaderGraphAssetBuilder] Missing HLSL file at {HlslPath}");
                return;
            }

            Assembly sgAsm = Assembly.Load("Unity.ShaderGraph.Editor");
            Assembly urpAsm = Assembly.Load("Unity.RenderPipelines.Universal.Editor");

            Type graphDataType = sgAsm.GetType("UnityEditor.ShaderGraph.GraphData");
            Type fileUtilsType = sgAsm.GetType("UnityEditor.ShaderGraph.FileUtilities");
            Type slotRefType = sgAsm.GetType("UnityEditor.Graphing.SlotReference");
            Type slotTypeEnum = sgAsm.GetType("UnityEditor.Graphing.SlotType");
            Type stageCapEnum = sgAsm.GetType("UnityEditor.ShaderGraph.ShaderStageCapability");
            Type hlslSourceEnum = sgAsm.GetType("UnityEditor.ShaderGraph.Drawing.HlslSourceType");
            Type uvChannelEnum = sgAsm.GetType("UnityEditor.ShaderGraph.Internal.UVChannel");

            Type universalTargetType = urpAsm.GetType("UnityEditor.Rendering.Universal.ShaderGraph.UniversalTarget");
            Type spriteUnlitSubTargetType = urpAsm.GetType("UnityEditor.Rendering.Universal.ShaderGraph.UniversalSpriteUnlitSubTarget");
            Type surfaceTypeEnum = urpAsm.GetType("UnityEditor.Rendering.Universal.ShaderGraph.SurfaceType");
            Type alphaModeEnum = urpAsm.GetType("UnityEditor.Rendering.Universal.ShaderGraph.AlphaMode");
            Type renderFaceEnum = urpAsm.GetType("UnityEditor.Rendering.Universal.ShaderGraph.RenderFace");

            object graph = Activator.CreateInstance(graphDataType);
            SetProp(graph, "assetGuid", AssetDatabase.AssetPathToGUID(ShaderGraphPath));
            SetProp(graph, "path", "Shader Graphs");

            // Configure URP 2D Sprite Unlit Target (emits Universal2D + UniversalForward, compatible with MeshRenderer & SpriteRenderer in Renderer2D)
            object target = Activator.CreateInstance(universalTargetType);
            object subTarget = Activator.CreateInstance(spriteUnlitSubTargetType);
            InvokeMethod(target, "TrySetActiveSubTarget", subTarget.GetType());
            SetProp(target, "surfaceType", Enum.Parse(surfaceTypeEnum, "Transparent"));
            SetProp(target, "alphaMode", Enum.Parse(alphaModeEnum, "Alpha"));
            SetProp(target, "renderFace", Enum.Parse(renderFaceEnum, "Both"));
            SetProp(target, "sort3DAs2DCompatible", true);
            SetProp(target, "disableTint", true);
            SetProp(target, "allowMaterialOverride", true);

            // Exact GraphUtil.NewGraphAction initialization sequence
            InvokeMethod(graph, "AddContexts");

            Type targetBaseType = sgAsm.GetType("UnityEditor.ShaderGraph.Target");
            Array targetArray = Array.CreateInstance(targetBaseType, 1);
            targetArray.SetValue(target, 0);

            Type blockDescType = sgAsm.GetType("UnityEditor.ShaderGraph.BlockFieldDescriptor");
            Type blockFieldsType = sgAsm.GetType("UnityEditor.ShaderGraph.BlockFields");
            Type vertDescType = blockFieldsType.GetNestedType("VertexDescription");
            Type surfDescType = blockFieldsType.GetNestedType("SurfaceDescription");

            Array blockArray = Array.CreateInstance(blockDescType, 5);
            blockArray.SetValue(vertDescType.GetField("Position").GetValue(null), 0);
            blockArray.SetValue(vertDescType.GetField("Normal").GetValue(null), 1);
            blockArray.SetValue(vertDescType.GetField("Tangent").GetValue(null), 2);
            blockArray.SetValue(surfDescType.GetField("BaseColor").GetValue(null), 3);
            blockArray.SetValue(surfDescType.GetField("Alpha").GetValue(null), 4);

            InvokeMethod(graph, "InitializeOutputs", targetArray, blockArray);

            Type categoryDataType = sgAsm.GetType("UnityEditor.ShaderGraph.CategoryData");
            object defaultCat = categoryDataType.GetMethod("DefaultCategory", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { null });
            InvokeMethod(graph, "AddCategory", defaultCat);

            // Retrieve active context block nodes (VertexDescription.Position, SurfaceDescription.BaseColor, SurfaceDescription.Alpha)
            object vertexPosBlock = FindBlock(graph, "VertexDescription.Position");
            object fragColorBlock = FindBlock(graph, "SurfaceDescription.BaseColor");
            object fragAlphaBlock = FindBlock(graph, "SurfaceDescription.Alpha");

            // Add exposed Blackboard properties
            object propBaseColor = AddColorProperty(sgAsm, graph, "Base Color", "_BaseColor", Color.white);
            object propFill = AddFloatProperty(sgAsm, graph, "Fill Percent", "_FillPercent", 1.0f, 0f, 1f);
            object propGrad = AddFloatProperty(sgAsm, graph, "Gradient Strength", "_GradientStrength", 0.35f, 0f, 1f);
            object propWaveAmp = AddFloatProperty(sgAsm, graph, "Wave Amplitude", "_WaveAmplitude", 0.025f, 0f, 0.25f);
            object propWaveFreq = AddFloatProperty(sgAsm, graph, "Wave Frequency", "_WaveFrequency", 6.5f, 0.5f, 24f);
            object propWaveSpeed = AddFloatProperty(sgAsm, graph, "Wave Speed", "_WaveSpeed", 3.4f, 0f, 20f);
            object propTilt = AddFloatProperty(sgAsm, graph, "Tilt Angle", "_TiltAngle", 0.0f, -180f, 180f);
            object propEdge = AddFloatProperty(sgAsm, graph, "Edge Highlight", "_EdgeHighlight", 0.55f, 0f, 1.5f);
            object propRefraction = AddFloatProperty(sgAsm, graph, "Refraction Strength", "_RefractionStrength", 0.30f, 0f, 1.5f);
            object propGloss = AddFloatProperty(sgAsm, graph, "Gloss Intensity", "_GlossIntensity", 0.65f, 0f, 1.5f);
            object propBubble = AddFloatProperty(sgAsm, graph, "Bubble Intensity", "_BubbleIntensity", 0.70f, 0f, 1.5f);
            object propDepthGlow = AddFloatProperty(sgAsm, graph, "Depth Glow", "_DepthGlow", 0.72f, 0f, 1.5f);
            object propAlpha = AddFloatProperty(sgAsm, graph, "Transparency", "_Transparency", 0.93f, 0f, 1f);

            // Create shared input nodes
            object posNode = CreateNode(sgAsm, graph, "UnityEditor.ShaderGraph.PositionNode", new Rect(-700, -320, 200, 140));
            SetEnumField(posNode, "m_Space", "Object");

            object uv0Node = CreateNode(sgAsm, graph, "UnityEditor.ShaderGraph.UVNode", new Rect(-700, -140, 180, 120));
            SetProp(uv0Node, "uvChannel", Enum.Parse(uvChannelEnum, "UV0"));

            object uv1Node = CreateNode(sgAsm, graph, "UnityEditor.ShaderGraph.UVNode", new Rect(-700, 10, 180, 120));
            SetProp(uv1Node, "uvChannel", Enum.Parse(uvChannelEnum, "UV1"));

            object timeNode = CreateNode(sgAsm, graph, "UnityEditor.ShaderGraph.TimeNode", new Rect(-700, 150, 180, 140));
            object vColorNode = CreateNode(sgAsm, graph, "UnityEditor.ShaderGraph.VertexColorNode", new Rect(-700, 310, 180, 120));

            // Property nodes
            object pnBaseColorV = CreatePropertyNode(sgAsm, graph, propBaseColor, new Rect(-700, 440, 180, 50));
            object pnFill = CreatePropertyNode(sgAsm, graph, propFill, new Rect(-700, 500, 180, 50));
            object pnGrad = CreatePropertyNode(sgAsm, graph, propGrad, new Rect(-700, 550, 180, 50));
            object pnWaveAmp = CreatePropertyNode(sgAsm, graph, propWaveAmp, new Rect(-700, 600, 180, 50));
            object pnWaveFreq = CreatePropertyNode(sgAsm, graph, propWaveFreq, new Rect(-700, 650, 180, 50));
            object pnWaveSpeed = CreatePropertyNode(sgAsm, graph, propWaveSpeed, new Rect(-700, 700, 180, 50));
            object pnTilt = CreatePropertyNode(sgAsm, graph, propTilt, new Rect(-700, 750, 180, 50));
            object pnEdge = CreatePropertyNode(sgAsm, graph, propEdge, new Rect(-700, 800, 180, 50));
            object pnRefraction = CreatePropertyNode(sgAsm, graph, propRefraction, new Rect(-700, 850, 180, 50));
            object pnGloss = CreatePropertyNode(sgAsm, graph, propGloss, new Rect(-700, 900, 180, 50));
            object pnBubble = CreatePropertyNode(sgAsm, graph, propBubble, new Rect(-700, 950, 180, 50));
            object pnDepthGlow = CreatePropertyNode(sgAsm, graph, propDepthGlow, new Rect(-700, 1000, 180, 50));
            object pnAlpha = CreatePropertyNode(sgAsm, graph, propAlpha, new Rect(-700, 1050, 180, 50));

            object inputSlot = Enum.Parse(slotTypeEnum, "Input");
            object outputSlot = Enum.Parse(slotTypeEnum, "Output");
            object stageAll = Enum.Parse(stageCapEnum, "All");

            // Vertex Custom Function Node
            object vertFn = CreateNode(sgAsm, graph, "UnityEditor.ShaderGraph.CustomFunctionNode", new Rect(-350, -240, 260, 260));
            SetProp(vertFn, "sourceType", Enum.Parse(hlslSourceEnum, "File"));
            SetProp(vertFn, "functionSource", hlslGuid);
            SetProp(vertFn, "functionName", "ComputeLiquidVertex");

            AddVec3Slot(sgAsm, vertFn, 0, "ObjectPosition", inputSlot, stageAll);
            AddVec2Slot(sgAsm, vertFn, 1, "UV0", inputSlot, stageAll);
            AddVec2Slot(sgAsm, vertFn, 2, "UV1", inputSlot, stageAll);
            AddVec1Slot(sgAsm, vertFn, 3, "TimeVal", inputSlot, stageAll);
            AddVec1Slot(sgAsm, vertFn, 4, "WaveAmplitude", inputSlot, stageAll);
            AddVec1Slot(sgAsm, vertFn, 5, "WaveFrequency", inputSlot, stageAll);
            AddVec1Slot(sgAsm, vertFn, 6, "WaveSpeed", inputSlot, stageAll);
            AddVec1Slot(sgAsm, vertFn, 7, "TiltAngle", inputSlot, stageAll);
            AddVec3Slot(sgAsm, vertFn, 8, "OutPosition", outputSlot, stageAll);

            ConnectSlots(graph, slotRefType, posNode, 0, vertFn, 0);
            ConnectSlots(graph, slotRefType, uv0Node, 0, vertFn, 1);
            ConnectSlots(graph, slotRefType, uv1Node, 0, vertFn, 2);
            ConnectSlots(graph, slotRefType, timeNode, 0, vertFn, 3);
            ConnectSlots(graph, slotRefType, pnWaveAmp, 0, vertFn, 4);
            ConnectSlots(graph, slotRefType, pnWaveFreq, 0, vertFn, 5);
            ConnectSlots(graph, slotRefType, pnWaveSpeed, 0, vertFn, 6);
            ConnectSlots(graph, slotRefType, pnTilt, 0, vertFn, 7);
            ConnectSlots(graph, slotRefType, vertFn, 8, vertexPosBlock, 0);

            // Fragment Custom Function Node
            object fragFn = CreateNode(sgAsm, graph, "UnityEditor.ShaderGraph.CustomFunctionNode", new Rect(-350, 180, 280, 420));
            SetProp(fragFn, "sourceType", Enum.Parse(hlslSourceEnum, "File"));
            SetProp(fragFn, "functionSource", hlslGuid);
            SetProp(fragFn, "functionName", "ComputeLiquidFragment");

            AddVec4Slot(sgAsm, fragFn, 0, "VertexColor", inputSlot, stageAll);
            AddVec4Slot(sgAsm, fragFn, 1, "BaseColor", inputSlot, stageAll);
            AddVec2Slot(sgAsm, fragFn, 2, "UV0", inputSlot, stageAll);
            AddVec2Slot(sgAsm, fragFn, 3, "UV1", inputSlot, stageAll);
            AddVec1Slot(sgAsm, fragFn, 4, "TimeVal", inputSlot, stageAll);
            AddVec1Slot(sgAsm, fragFn, 5, "FillPercent", inputSlot, stageAll);
            AddVec1Slot(sgAsm, fragFn, 6, "GradientStrength", inputSlot, stageAll);
            AddVec1Slot(sgAsm, fragFn, 7, "WaveAmplitude", inputSlot, stageAll);
            AddVec1Slot(sgAsm, fragFn, 8, "WaveFrequency", inputSlot, stageAll);
            AddVec1Slot(sgAsm, fragFn, 9, "WaveSpeed", inputSlot, stageAll);
            AddVec1Slot(sgAsm, fragFn, 10, "EdgeHighlight", inputSlot, stageAll);
            AddVec1Slot(sgAsm, fragFn, 11, "RefractionStrength", inputSlot, stageAll);
            AddVec1Slot(sgAsm, fragFn, 12, "GlossIntensity", inputSlot, stageAll);
            AddVec1Slot(sgAsm, fragFn, 13, "BubbleIntensity", inputSlot, stageAll);
            AddVec1Slot(sgAsm, fragFn, 14, "DepthGlow", inputSlot, stageAll);
            AddVec1Slot(sgAsm, fragFn, 15, "Transparency", inputSlot, stageAll);
            AddVec3Slot(sgAsm, fragFn, 16, "OutColor", outputSlot, stageAll);
            AddVec1Slot(sgAsm, fragFn, 17, "OutAlpha", outputSlot, stageAll);

            ConnectSlots(graph, slotRefType, vColorNode, 0, fragFn, 0);
            ConnectSlots(graph, slotRefType, pnBaseColorV, 0, fragFn, 1);
            ConnectSlots(graph, slotRefType, uv0Node, 0, fragFn, 2);
            ConnectSlots(graph, slotRefType, uv1Node, 0, fragFn, 3);
            ConnectSlots(graph, slotRefType, timeNode, 0, fragFn, 4);
            ConnectSlots(graph, slotRefType, pnFill, 0, fragFn, 5);
            ConnectSlots(graph, slotRefType, pnGrad, 0, fragFn, 6);
            ConnectSlots(graph, slotRefType, pnWaveAmp, 0, fragFn, 7);
            ConnectSlots(graph, slotRefType, pnWaveFreq, 0, fragFn, 8);
            ConnectSlots(graph, slotRefType, pnWaveSpeed, 0, fragFn, 9);
            ConnectSlots(graph, slotRefType, pnEdge, 0, fragFn, 10);
            ConnectSlots(graph, slotRefType, pnRefraction, 0, fragFn, 11);
            ConnectSlots(graph, slotRefType, pnGloss, 0, fragFn, 12);
            ConnectSlots(graph, slotRefType, pnBubble, 0, fragFn, 13);
            ConnectSlots(graph, slotRefType, pnDepthGlow, 0, fragFn, 14);
            ConnectSlots(graph, slotRefType, pnAlpha, 0, fragFn, 15);
            ConnectSlots(graph, slotRefType, fragFn, 16, fragColorBlock, 0);
            ConnectSlots(graph, slotRefType, fragFn, 17, fragAlphaBlock, 0);

            InvokeMethod(graph, "OnEnable");
            InvokeMethod(graph, "ValidateGraph");

            MethodInfo writeMethod = fileUtilsType.GetMethod("WriteShaderGraphToDisk", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            writeMethod.Invoke(null, new object[] { ShaderGraphPath, graph });

            AssetDatabase.ImportAsset(ShaderGraphPath, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.Refresh();

            Shader compiled = AssetDatabase.LoadAssetAtPath<Shader>(ShaderGraphPath);
            if (compiled == null)
            {
                Debug.LogError("[ShaderGraphAssetBuilder] LiquidShader failed to import as Shader!");
                return;
            }

            bool hasErrors = ShaderUtil.ShaderHasError(compiled);
            Debug.Log($"[ShaderGraphAssetBuilder] LiquidShader imported. HasErrors={hasErrors}, Name={compiled.name}");

            CreateLiquidMaterials(compiled);
        }

        private static void CreateLiquidMaterials(Shader liquidShader)
        {
            if (!System.IO.Directory.Exists("Assets/Materials/Liquid"))
                System.IO.Directory.CreateDirectory("Assets/Materials/Liquid");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(LiquidMaterialPath);
            if (mat == null)
            {
                mat = new Material(liquidShader);
                AssetDatabase.CreateAsset(mat, LiquidMaterialPath);
            }
            else
            {
                mat.shader = liquidShader;
            }
            ConfigureDefaultLiquidProps(mat);
            EditorUtility.SetDirty(mat);

            Material streamMat = AssetDatabase.LoadAssetAtPath<Material>(PourStreamMaterialPath);
            if (streamMat == null)
            {
                streamMat = new Material(liquidShader);
                AssetDatabase.CreateAsset(streamMat, PourStreamMaterialPath);
            }
            else
            {
                streamMat.shader = liquidShader;
            }
            ConfigureDefaultLiquidProps(streamMat);
            streamMat.SetFloat("_WaveAmplitude", 0.0f);
            streamMat.SetFloat("_BubbleIntensity", 0.20f);
            streamMat.SetFloat("_DepthGlow", 0.45f);
            streamMat.SetFloat("_Transparency", 0.96f);
            EditorUtility.SetDirty(streamMat);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void ConfigureDefaultLiquidProps(Material mat)
        {
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_FillPercent", 1.0f);
            mat.SetFloat("_GradientStrength", 0.72f);
            mat.SetFloat("_WaveAmplitude", 0.015f);
            mat.SetFloat("_WaveFrequency", 7.2f);
            mat.SetFloat("_WaveSpeed", 3.8f);
            mat.SetFloat("_TiltAngle", 0.0f);
            mat.SetFloat("_EdgeHighlight", 0.85f);
            mat.SetFloat("_RefractionStrength", 0.45f);
            mat.SetFloat("_GlossIntensity", 0.92f);
            mat.SetFloat("_BubbleIntensity", 0.72f);
            mat.SetFloat("_DepthGlow", 0.72f);
            mat.SetFloat("_Transparency", 0.93f);
        }

        private static object AddColorProperty(Assembly sgAsm, object graph, string displayName, string refName, Color defaultColor)
        {
            Type t = sgAsm.GetType("UnityEditor.ShaderGraph.Internal.ColorShaderProperty");
            object p = Activator.CreateInstance(t, true);
            SetProp(p, "displayName", displayName);
            SetProp(p, "overrideReferenceName", refName);
            SetProp(p, "generatePropertyBlock", true);
            SetProp(p, "value", defaultColor);
            InvokeMethod(graph, "AddGraphInput", p, -1);
            return p;
        }

        private static object AddFloatProperty(Assembly sgAsm, object graph, string displayName, string refName, float defaultVal, float minVal, float maxVal)
        {
            Type t = sgAsm.GetType("UnityEditor.ShaderGraph.Internal.Vector1ShaderProperty");
            object p = Activator.CreateInstance(t, true);
            SetProp(p, "displayName", displayName);
            SetProp(p, "overrideReferenceName", refName);
            SetProp(p, "generatePropertyBlock", true);
            SetProp(p, "value", defaultVal);
            Type floatTypeEnum = sgAsm.GetType("UnityEditor.ShaderGraph.Internal.FloatType");
            SetProp(p, "floatType", Enum.Parse(floatTypeEnum, "Slider"));
            SetProp(p, "rangeValues", new Vector2(minVal, maxVal));
            InvokeMethod(graph, "AddGraphInput", p, -1);
            return p;
        }

        private static object CreateNode(Assembly sgAsm, object graph, string typeName, Rect pos)
        {
            Type t = sgAsm.GetType(typeName);
            object node = Activator.CreateInstance(t);
            SetDrawPosition(node, pos);
            InvokeMethod(graph, "AddNode", node, false);
            return node;
        }

        private static object CreatePropertyNode(Assembly sgAsm, object graph, object prop, Rect pos)
        {
            Type t = sgAsm.GetType("UnityEditor.ShaderGraph.PropertyNode");
            object node = Activator.CreateInstance(t);
            SetDrawPosition(node, pos);
            InvokeMethod(graph, "AddNode", node, false);
            SetProp(node, "property", prop);
            return node;
        }

        private static object FindBlock(object graph, string serializedDescriptor)
        {
            Assembly sgAsm = graph.GetType().Assembly;
            Type nodeBase = sgAsm.GetType("UnityEditor.ShaderGraph.AbstractMaterialNode");
            MethodInfo getNodes = graph.GetType().GetMethod("GetNodes", BindingFlags.Public | BindingFlags.Instance).MakeGenericMethod(nodeBase);
            var nodes = (System.Collections.IEnumerable)getNodes.Invoke(graph, null);
            foreach (object n in nodes)
            {
                PropertyInfo descProp = n.GetType().GetProperty("serializedDescriptor", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                string desc = descProp != null ? (string)descProp.GetValue(n) : null;
                if (desc == serializedDescriptor)
                    return n;
                PropertyInfo nameProp = n.GetType().GetProperty("name", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                string nm = nameProp != null ? (string)nameProp.GetValue(n) : null;
                if (nm == serializedDescriptor)
                    return n;
            }
            return null;
        }

        private static void SetDrawPosition(object node, Rect rect)
        {
            PropertyInfo dsProp = node.GetType().GetProperty("drawState");
            object ds = dsProp.GetValue(node);
            PropertyInfo posProp = ds.GetType().GetProperty("position");
            posProp.SetValue(ds, rect);
            dsProp.SetValue(node, ds);
        }

        private static void AddVec1Slot(Assembly sgAsm, object node, int id, string name, object slotType, object stageCap)
        {
            Type t = sgAsm.GetType("UnityEditor.ShaderGraph.Vector1MaterialSlot");
            object slot = Activator.CreateInstance(t, id, name, name, slotType, 0f, stageCap, "", false, false);
            InvokeMethod(node, "AddSlot", slot, true);
        }

        private static void AddVec2Slot(Assembly sgAsm, object node, int id, string name, object slotType, object stageCap)
        {
            Type t = sgAsm.GetType("UnityEditor.ShaderGraph.Vector2MaterialSlot");
            object slot = Activator.CreateInstance(t, id, name, name, slotType, Vector2.zero, stageCap, "X", "Y", false, false);
            InvokeMethod(node, "AddSlot", slot, true);
        }

        private static void AddVec3Slot(Assembly sgAsm, object node, int id, string name, object slotType, object stageCap)
        {
            Type t = sgAsm.GetType("UnityEditor.ShaderGraph.Vector3MaterialSlot");
            object slot = Activator.CreateInstance(t, id, name, name, slotType, Vector3.zero, stageCap, "X", "Y", "Z", false);
            InvokeMethod(node, "AddSlot", slot, true);
        }

        private static void AddVec4Slot(Assembly sgAsm, object node, int id, string name, object slotType, object stageCap)
        {
            Type t = sgAsm.GetType("UnityEditor.ShaderGraph.Vector4MaterialSlot");
            object slot = Activator.CreateInstance(t, id, name, name, slotType, Vector4.zero, stageCap, "X", "Y", "Z", "W", false);
            InvokeMethod(node, "AddSlot", slot, true);
        }

        private static void ConnectSlots(object graph, Type slotRefType, object fromNode, int fromSlotId, object toNode, int toSlotId)
        {
            Type matSlotType = graph.GetType().Assembly.GetType("UnityEditor.ShaderGraph.MaterialSlot");
            MethodInfo findSlotFrom = FindGenericFindSlot(fromNode.GetType()).MakeGenericMethod(matSlotType);
            MethodInfo findSlotTo = FindGenericFindSlot(toNode.GetType()).MakeGenericMethod(matSlotType);
            object fromSlot = findSlotFrom.Invoke(fromNode, new object[] { fromSlotId });
            object toSlot = findSlotTo.Invoke(toNode, new object[] { toSlotId });

            object fromRef = fromSlot.GetType().GetProperty("slotReference").GetValue(fromSlot);
            object toRef = toSlot.GetType().GetProperty("slotReference").GetValue(toSlot);
            InvokeMethod(graph, "Connect", fromRef, toRef);
        }

        private static MethodInfo FindGenericFindSlot(Type nodeType)
        {
            foreach (MethodInfo m in nodeType.GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (m.Name == "FindSlot" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1)
                    return m;
            }
            return null;
        }

        private static void SetProp(object target, string propName, object val)
        {
            PropertyInfo p = target.GetType().GetProperty(propName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (p != null)
                p.SetValue(target, val);
            else
                Debug.LogWarning($"[ShaderGraphAssetBuilder] Missing property {propName} on {target.GetType().Name}");
        }

        private static void SetEnumProp(object target, string propName, string enumValueName)
        {
            PropertyInfo p = target.GetType().GetProperty(propName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (p != null)
                p.SetValue(target, Enum.Parse(p.PropertyType, enumValueName));
        }

        private static void SetEnumField(object target, string fieldName, string enumValueName)
        {
            Type t = target.GetType();
            while (t != null)
            {
                FieldInfo f = t.GetField(fieldName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                if (f != null)
                {
                    f.SetValue(target, Enum.Parse(f.FieldType, enumValueName));
                    return;
                }
                t = t.BaseType;
            }
            Debug.LogWarning($"[ShaderGraphAssetBuilder] Missing field {fieldName} on {target.GetType().Name}");
        }

        private static object InvokeMethod(object target, string methodName, params object[] args)
        {
            foreach (MethodInfo m in target.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            {
                if (m.Name != methodName) continue;
                ParameterInfo[] ps = m.GetParameters();
                if (ps.Length == args.Length)
                    return m.Invoke(target, args);
            }
            Debug.LogWarning($"[ShaderGraphAssetBuilder] Method {methodName} with {args.Length} args not found on {target.GetType().Name}");
            return null;
        }

        private static object GetMethodResult(object target, string methodName)
        {
            foreach (MethodInfo m in target.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            {
                if (m.Name == methodName && !m.IsGenericMethodDefinition && m.GetParameters().Length == 0)
                    return m.Invoke(target, null);
            }
            return null;
        }
    }
}
