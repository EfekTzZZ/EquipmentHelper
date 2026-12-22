using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using Hexa.NET.ImGui;
using ItemFilterLibrary;

namespace EquipmentHelper;
public partial class EquipmentHelper
{
    private Rating db;
    private string dbError="";
    public override bool Initialise(){
        try{db=Rating.Load();}catch(Exception e){dbError=e.Message;}
        return base.Initialise();
    }
    private Result Evaluate(ItemData item,string path){
        try{
            int rarity=(int)item.Rarity;
            if(!Settings.Automatic||db==null||!(rarity==1?Settings.Magic:rarity==2&&Settings.Rare))return null;
            if(!db.bases.ContainsKey(path))path=item.Path;
            if(!db.bases.TryGetValue(path,out var basis))return Result.Review("Unknown base: "+path);
            var pool=db.pools[basis.pool];
            var rolls=new Dictionary<string,int[]>();
            foreach(var mod in item.ModsInfo.ExplicitMods){
                var id=mod.ModRecord?.Key;
                if(id==null||!pool.ContainsKey(id))id=mod.RawName;
                if(id==null||!pool.ContainsKey(id))id=mod.Name;
                if(id==null||!pool.ContainsKey(id))
                    id=$"UNKNOWN #{rolls.Count+1}: {mod.ModRecord?.Key} / {mod.RawName} / {mod.Name}";
                var vals=mod.Values?.ToArray();
                if(!rolls.TryAdd(id,vals==null||vals.Length==0?null:vals))return Result.Review("Duplicate: "+id);
            }
            return db.Score(path,(int)item.ItemLevel,rarity==1,rolls,item.IsCorrupted||item.IsMirrored,Settings.Mode);
        }catch(Exception e){return Result.Review(e.Message);}
    }
    private static readonly string[] labels={"HIGH_CHECK","PRICE_CHECK","CRAFT","CHECK","REVIEW"};
    private static readonly string[] shortNames={"HIGH","PRICE","CRAFT","CHECK","REVIEW"};
    private static readonly string[] modes={"Relaxed","Normal","Strict"};
    private int Palette(int i)=>Settings.Colors.GetValueOrDefault(labels[i],new[]{Color.Orchid,Color.SpringGreen,Color.DeepSkyBlue,Color.Gold,Color.Silver}[i].ToArgb());
    private void AutoEditor(){
        if(db==null)ImGui.TextWrapped("Rating unavailable: "+dbError);
        Settings.Automatic=Check("Automatic rating",Settings.Automatic);
        ImGui.SameLine();Settings.Magic=Check("Magic",Settings.Magic);
        ImGui.SameLine();Settings.Rare=Check("Rare",Settings.Rare);
        Settings.QualityOnly=Check("Only good items",Settings.QualityOnly);
        if(Settings.QualityOnly)
            ImGui.TextWrapped("Magic: 2 strong mods. Rare: 3 strong mods, 4 for 5-6 affixes. Boots require strong movement speed. Unknown affixes count as zero. Manual groups stay active.");
        Settings.Mode=Math.Clamp(Settings.Mode,0,2);
        if(ImGui.BeginCombo("Strictness",modes[Settings.Mode])){
            for(int i=0;i<3;i++)if(ImGui.Selectable(modes[i],Settings.Mode==i))Settings.Mode=i;
            ImGui.EndCombo();
        }
        if(Settings.Automatic){
            int reviews=rows.Count(x=>x.Rating?.Label=="REVIEW");
            if(reviews>0)ImGui.TextWrapped($"REVIEW: {reviews} unresolved items. See Debug / Detected equipment.");
        }
        if(ImGui.CollapsingHeader("Rating display & colors",ImGuiTreeNodeFlags.None)){
            Settings.Score=Check("Show score",Settings.Score);
            Settings.Details=Check("Details on hover",Settings.Details);
            if(!Settings.QualityOnly){
                Settings.Review=Check("Show REVIEW labels",Settings.Review);
                Settings.Checks=Check("Show CHECK labels",Settings.Checks);
            }
            for(int i=0;i<labels.Length;i++){
                var v=ToVec(Color.FromArgb(Palette(i)));
                if(ImGui.ColorEdit4(labels[i],ref v)){
                    v=Vector4.Clamp(v,Vector4.Zero,Vector4.One);
                    Settings.Colors[labels[i]]=Color.FromArgb(255,(int)(255*v.X),(int)(255*v.Y),(int)(255*v.Z)).ToArgb();
                }
            }
            ImGui.TextWrapped("Manual groups keep their frame color. Ratings are estimates, not market prices.");
            ImGui.Text("Database "+db?.export+" + Abyss supplement 3.2");
        }
        ImGui.Separator();
    }
}
