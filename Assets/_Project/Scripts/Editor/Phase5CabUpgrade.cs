using System.Collections.Generic;
using LastTrain.Cockpit;
using LastTrain.Train;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Фаза 5 в префабе кабины: вагон за кабиной с дверями по обе стороны, TrainDoors, правый пульт дверей
    /// с лампами и табло подъезда к станции. Повторный запуск ничего не дублирует.
    /// </summary>
    static class Phase5CabUpgrade
    {
        public const float CarLength = 19f;
        public const float CarHalfWidth = 1.3f;
        const float DoorWidth = 1.3f;
        const float DoorHeight = 1.95f;
        const float RoofHeight = 2.3f;
        static readonly float[] DoorCenters = { -3.5f, -8f, -12.5f, -17f };

        static readonly Color DoorLampColor = new(1f, 0.8f, 0.2f);
        static readonly Color BrakeLampColor = new(1f, 0.35f, 0.1f);

        public static void Upgrade()
        {
            var root = PrefabUtility.LoadPrefabContents(Phase3CabBuilder.CabPrefabPath);
            try
            {
                var cab = root.transform;
                BuildSideWindows(cab);
                var doors = cab.GetComponent<TrainDoors>();
                if (doors == null)
                    doors = BuildCarBody(cab);
                if (cab.Find("Door Console") == null)
                    BuildDoorConsole(cab, doors);
                if (cab.Find("Station Display") == null)
                    BuildStationDisplay(cab);
                PrefabUtility.SaveAsPrefabAsset(root, Phase3CabBuilder.CabPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Боковые окна кабины: машинист должен видеть платформу и знак «СТОП» сбоку.</summary>
        static void BuildSideWindows(Transform cab)
        {
            var shell = cab.Find("Shell");
            foreach (var sideSign in new[] { -1f, 1f })
            {
                var name = sideSign < 0f ? "Wall Left" : "Wall Right";
                var solid = shell.Find(name);
                if (solid == null)
                    continue;
                Object.DestroyImmediate(solid.gameObject);

                var x = sideSign * 0.8f;
                var m = GrayboxKit.PanelMaterial;
                // Проём окна: по высоте 0.95–1.85 м, вдоль кабины от -0.55 до 0.75 м.
                GrayboxKit.Primitive(PrimitiveType.Cube, $"{name} Lower", shell, new Vector3(x, 0.475f, 0.1f), new Vector3(0.05f, 0.95f, 1.8f), m);
                GrayboxKit.Primitive(PrimitiveType.Cube, $"{name} Upper", shell, new Vector3(x, 1.975f, 0.1f), new Vector3(0.05f, 0.25f, 1.8f), m);
                GrayboxKit.Primitive(PrimitiveType.Cube, $"{name} Rear Pillar", shell, new Vector3(x, 1.4f, -0.675f), new Vector3(0.05f, 0.9f, 0.25f), m);
                GrayboxKit.Primitive(PrimitiveType.Cube, $"{name} Front Pillar", shell, new Vector3(x, 1.4f, 0.875f), new Vector3(0.05f, 0.9f, 0.25f), m);
            }
        }

        static TrainDoors BuildCarBody(Transform cab)
        {
            var body = GrayboxKit.Empty("Car Body", cab, new Vector3(0f, 0f, -0.8f)).transform;
            var m = GrayboxKit.CarBodyMaterial;
            var centerZ = -CarLength * 0.5f;
            GrayboxKit.Primitive(PrimitiveType.Cube, "Floor", body, new Vector3(0f, -0.05f, centerZ), new Vector3(CarHalfWidth * 2f, 0.1f, CarLength), GrayboxKit.HousingMaterial);
            GrayboxKit.Primitive(PrimitiveType.Cube, "Underframe", body, new Vector3(0f, -0.5f, centerZ), new Vector3(CarHalfWidth * 2f - 0.2f, 0.8f, CarLength), GrayboxKit.HousingMaterial);
            GrayboxKit.Primitive(PrimitiveType.Cube, "Roof", body, new Vector3(0f, RoofHeight, centerZ), new Vector3(CarHalfWidth * 2f, 0.1f, CarLength), m);
            GrayboxKit.Primitive(PrimitiveType.Cube, "End Wall", body, new Vector3(0f, RoofHeight * 0.5f, -CarLength), new Vector3(CarHalfWidth * 2f, RoofHeight, 0.08f), m);

            var leftLeaves = new List<(Transform, Vector3)>();
            var rightLeaves = new List<(Transform, Vector3)>();
            foreach (var sideSign in new[] { -1f, 1f })
            {
                var sideName = sideSign < 0f ? "Left" : "Right";
                var wallX = sideSign * CarHalfWidth;
                // Простенки между дверными проёмами.
                var edges = new List<float> { 0f };
                foreach (var center in DoorCenters)
                {
                    edges.Add(center + DoorWidth * 0.5f);
                    edges.Add(center - DoorWidth * 0.5f);
                }
                edges.Add(-CarLength);
                for (var i = 0; i < edges.Count; i += 2)
                {
                    var from = edges[i];
                    var to = edges[i + 1];
                    GrayboxKit.Primitive(PrimitiveType.Cube, $"Wall {sideName} {i / 2}", body, new Vector3(wallX, RoofHeight * 0.5f, (from + to) * 0.5f), new Vector3(0.06f, RoofHeight, from - to), m);
                }
                foreach (var center in DoorCenters)
                {
                    GrayboxKit.Primitive(PrimitiveType.Cube, $"Door Header {sideName}", body, new Vector3(wallX, (DoorHeight + RoofHeight) * 0.5f, center), new Vector3(0.06f, RoofHeight - DoorHeight, DoorWidth), m);
                    // Створки снаружи стены: при открытии уезжают вдоль вагона на простенки.
                    var leafX = sideSign * (CarHalfWidth + 0.04f);
                    var front = GrayboxKit.Primitive(PrimitiveType.Cube, $"Door {sideName} Front", body, new Vector3(leafX, DoorHeight * 0.5f, center + DoorWidth * 0.25f), new Vector3(0.04f, DoorHeight, DoorWidth * 0.5f), GrayboxKit.CarDoorMaterial);
                    var back = GrayboxKit.Primitive(PrimitiveType.Cube, $"Door {sideName} Back", body, new Vector3(leafX, DoorHeight * 0.5f, center - DoorWidth * 0.25f), new Vector3(0.04f, DoorHeight, DoorWidth * 0.5f), GrayboxKit.CarDoorMaterial);
                    var list = sideSign < 0f ? leftLeaves : rightLeaves;
                    list.Add((front.transform, new Vector3(0f, 0f, DoorWidth * 0.48f)));
                    list.Add((back.transform, new Vector3(0f, 0f, -DoorWidth * 0.48f)));
                }
            }

            // Скамьи вдоль бортов — места для пассажиров (Фаза 6).
            for (var i = 0; i < DoorCenters.Length - 1; i++)
            {
                var z = (DoorCenters[i] + DoorCenters[i + 1]) * 0.5f;
                foreach (var sideSign in new[] { -1f, 1f })
                    GrayboxKit.Primitive(PrimitiveType.Cube, "Bench", body, new Vector3(sideSign * (CarHalfWidth - 0.3f), 0.42f, z), new Vector3(0.45f, 0.1f, 3f), GrayboxKit.HousingMaterial);
                GrayboxKit.Primitive(PrimitiveType.Cylinder, "Pole", body, new Vector3(0f, RoofHeight * 0.5f, z), new Vector3(0.04f, RoofHeight * 0.5f, 0.04f), GrayboxKit.MetalMaterial);
            }

            var audioGo = GrayboxKit.Empty("Door Audio", body, new Vector3(0f, 1.5f, -2f));
            var audio = audioGo.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0.6f;
            audio.minDistance = 2f;

            var doors = cab.gameObject.AddComponent<TrainDoors>();
            var so = new SerializedObject(doors);
            so.FindProperty("tractionInterlock").objectReferenceValue = cab.GetComponent<TractionInterlock>();
            FillLeaves(so.FindProperty("leftLeaves"), leftLeaves);
            FillLeaves(so.FindProperty("rightLeaves"), rightLeaves);
            so.FindProperty("audioSource").objectReferenceValue = audio;
            so.FindProperty("openClip").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.DoorOpen);
            so.FindProperty("closeClip").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.DoorClose);
            so.FindProperty("deniedClip").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.ErrorBuzz);
            so.ApplyModifiedPropertiesWithoutUndo();
            return doors;
        }

        static void FillLeaves(SerializedProperty array, List<(Transform leaf, Vector3 offset)> leaves)
        {
            array.arraySize = leaves.Count;
            for (var i = 0; i < leaves.Count; i++)
            {
                var element = array.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("transform").objectReferenceValue = leaves[i].leaf;
                element.FindPropertyRelative("openOffset").vector3Value = leaves[i].offset;
            }
        }

        static void BuildDoorConsole(Transform cab, TrainDoors doors)
        {
            // Пульт справа от сиденья под правую руку (GDD, разделы 7.3–7.4), наклонён к машинисту.
            var console = GrayboxKit.Empty("Door Console", cab, new Vector3(0.34f, 0.84f, 0.22f), Quaternion.Euler(-30f, -40f, 0f)).transform;
            GrayboxKit.Primitive(PrimitiveType.Cube, "Slab", console, new Vector3(0f, -0.022f, 0.02f), new Vector3(0.24f, 0.02f, 0.2f), GrayboxKit.PanelMaterial);
            GrayboxKit.Primitive(PrimitiveType.Cube, "Stand", cab, new Vector3(0.36f, 0.4f, 0.24f), new Vector3(0.16f, 0.8f, 0.16f), GrayboxKit.PanelMaterial);

            var openL = CockpitButtonFactory.Create(console, Spec("door_open_left", "OPEN L"), new Vector3(-0.055f, 0f, 0.02f));
            var closeL = CockpitButtonFactory.Create(console, Spec("door_close_left", "CLOSE L"), new Vector3(-0.055f, 0f, -0.045f));
            var openR = CockpitButtonFactory.Create(console, Spec("door_open_right", "OPEN R"), new Vector3(0.055f, 0f, 0.02f));
            var closeR = CockpitButtonFactory.Create(console, Spec("door_close_right", "CLOSE R"), new Vector3(0.055f, 0f, -0.045f));
            UnityEventTools.AddPersistentListener(openL.onPressed, doors.OpenLeft);
            UnityEventTools.AddPersistentListener(closeL.onPressed, doors.CloseLeft);
            UnityEventTools.AddPersistentListener(openR.onPressed, doors.OpenRight);
            UnityEventTools.AddPersistentListener(closeR.onPressed, doors.CloseRight);

            AddDoorLamp(console, doors, DoorSide.Left, new Vector3(-0.055f, 0f, 0.075f), "DOORS L");
            AddDoorLamp(console, doors, DoorSide.Right, new Vector3(0.055f, 0f, 0.075f), "DOORS R");
        }

        static CockpitButtonFactory.Spec Spec(string id, string label)
        {
            var open = id.Contains("open");
            return new CockpitButtonFactory.Spec { id = id, label = label, radius = 0.018f, color = open ? new Color(0.3f, 0.8f, 0.35f) : new Color(0.85f, 0.25f, 0.2f) };
        }

        static void AddDoorLamp(Transform console, TrainDoors doors, DoorSide side, Vector3 position, string label)
        {
            var lamp = IndicatorLampFactory.Create(console, $"Doors{side}", position, DoorLampColor);
            GrayboxKit.Label($"{label} Label", console, position + new Vector3(0f, 0.001f, 0.022f), Quaternion.Euler(90f, 0f, 0f), label, 0.0016f, new Color(0.85f, 0.85f, 0.8f));
            var indicator = lamp.gameObject.AddComponent<DoorIndicator>();
            var so = new SerializedObject(indicator);
            so.FindProperty("doors").objectReferenceValue = doors;
            so.FindProperty("side").enumValueIndex = (int)side;
            so.FindProperty("lamp").objectReferenceValue = lamp;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void BuildStationDisplay(Transform cab)
        {
            var display = GrayboxKit.Empty("Station Display", cab, new Vector3(0.36f, 0.95f, 0.8f), Quaternion.Euler(12f, 10f, 0f)).transform;
            var label = GrayboxKit.Label("Text", display, Vector3.zero, Quaternion.identity, "NEXT", 0.0028f, new Color(0.6f, 0.95f, 1f));
            label.anchor = TextAnchor.MiddleLeft;
            label.alignment = TextAlignment.Left;
            var brakeLamp = IndicatorLampFactory.Create(display, "BrakeHint", new Vector3(-0.04f, 0f, 0f), BrakeLampColor, 0.024f);
            brakeLamp.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var component = display.gameObject.AddComponent<StationApproachDisplay>();
            var so = new SerializedObject(component);
            so.FindProperty("label").objectReferenceValue = label;
            so.FindProperty("brakeLamp").objectReferenceValue = brakeLamp;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
