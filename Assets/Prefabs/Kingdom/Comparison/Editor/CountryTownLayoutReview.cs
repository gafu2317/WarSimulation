using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace WarSimulation.CountryComparison.Editor
{
    public static class CountryTownLayoutReview
    {
        const string Report = "Artifacts/TownLayout";

        [MenuItem("WarSim/Country/Town Layout/Validate Scene Links")]
        public static void ValidateSceneLinks()
        {
            var view=Object.FindAnyObjectByType<CountryComparisonView>();
            var failures=new System.Collections.Generic.List<string>();
            var layer=Object.FindFirstObjectByType<CountryFacilityLayer>(FindObjectsInactive.Include);
            var targets=layer.Targets;
            foreach(var target in targets)
                if(target.building==null || !view.cities.Any(c=>target.building.IsChildOf(c.transform))) failures.Add("Stale facility target: "+target.name);
            foreach(var type in new[]{typeof(CountryFacilityLayer),typeof(CountryMinimapViewport),typeof(CountryGovernmentPanel)})
                foreach(var component in Object.FindObjectsByType(type,FindObjectsInactive.Include,FindObjectsSortMode.None))
                {
                    var data=new SerializedObject(component);
                    var reference=data.FindProperty("_country")??data.FindProperty("_comparison");
                    if(reference==null || reference.objectReferenceValue!=view) failures.Add("Stale comparison reference: "+type.Name);
                }
            if(view.hiddenCountryGround.Length!=2 || view.hiddenCountryGround.Any(g=>g==null))failures.Add("Missing hidden-country meadow.");
            if(targets.Count!=30) failures.Add("Expected 30 facility targets, found "+targets.Count);
            var plan = JsonConvert.DeserializeObject<Newtonsoft.Json.Linq.JObject>(File.ReadAllText("Assets/Data/CountryComparison/town_plan.json"));
            var castle = plan["buildings"].First(b => (string)b["name"] == "Royal_Castle");
            if(Mathf.Abs(view.initialFocus.x-(float)castle["x"])>.01f || Mathf.Abs(view.initialFocus.z-(float)castle["z"])>.01f)
                failures.Add("Initial camera does not target the relocated palace.");
            Directory.CreateDirectory(Report);
            File.WriteAllText(Report+"/scene_links.json",JsonConvert.SerializeObject(new{status=failures.Count==0?"PASS":"FAIL",facilityTargets=targets.Count,failures},Formatting.Indented));
            if(failures.Count>0)throw new InvalidOperationException(string.Join("\n",failures));
        }
    }
}
