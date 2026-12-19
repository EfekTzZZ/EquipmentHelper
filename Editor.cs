using System;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using System.Linq;
using Hexa.NET.ImGui;

namespace EquipmentHelper;

public partial class EquipmentHelper
{
    private string openId="", confirm="";
    private readonly Dictionary<string,string> searches=new();
    private static readonly string[] tabs={"Match","Required (AND)","Excluded (NOT)"};
    private static bool Check(string label,bool value)
    {
        ImGui.Checkbox(label,ref value);
        return value;
    }
    private static int Number(string label,int value,int low,int high)
    {
        ImGui.SetNextItemWidth(116);
        ImGui.InputInt(label,ref value,1,1);
        return Math.Clamp(value,low,high);
    }
    public override void DrawSettings()
    {
        ImGui.Text("EquipmentHelper   /   Equipment   /   v3.0");
        Settings.Enable.Value=Check("Enable",Settings.Enable.Value);
        ImGui.SameLine();
        Settings.Overlay=Check("Overlay",Settings.Overlay);
        ImGui.SameLine();
        Settings.Labels=Check("Group labels",Settings.Labels);
        Settings.Thickness=Number("Border thickness",Settings.Thickness,1,8);
        ImGui.Separator();
        AutoEditor();
        if(ImGui.BeginCombo("Item type",selected))
        {
            foreach(var type in Gear.Types)
            {
                int n=Groups.Count(g=>g.Category==type);
                if(ImGui.Selectable($"{type}  ({n})",selected==type))selected=type;
            }
            ImGui.EndCombo();
        }
        ImGui.SetNextItemOpen(true,ImGuiCond.Once);
        if(ImGui.CollapsingHeader($"{selected}   ({Groups.Count(g=>g.Category==selected)} groups)###equipment",ImGuiTreeNodeFlags.None))
        {
            if(ImGui.Button("+ Add group"))
            {
                var g=new Group{Category=selected,Name=selected+" "+(Groups.Count(x=>x.Category==selected)+1)};
                Groups.Add(g);openId=g.Id;
            }
            ImGui.SameLine();
            ImGui.TextDisabled("Identified items only");
            foreach(var g in Groups.Where(x=>x.Category==selected).ToArray())
            {
                ImGui.PushID(g.Id);
                var color=ToVec(Color.FromArgb(g.Color));
                ImGui.ColorButton("##preview",color);
                ImGui.SameLine();
                if(openId==g.Id){ImGui.SetNextItemOpen(true,ImGuiCond.Always);openId="";}
                int count=rows.Count(x=>g.Applies(x.Type) && g.Accept(x.Values));
                if(ImGui.TreeNodeEx($"{g.Name}   [{count} hits] {(g.Enabled?"":"OFF")}###rule",ImGuiTreeNodeFlags.None))
                {
                    g.Enabled=Check("Enabled",g.Enabled);ImGui.SameLine();
                    g.Priority=Check("Priority highlight",g.Priority);
                    string name=g.Name;
                    if(ImGui.InputText("Name",ref name,64))g.Name=name;
                    if(ImGui.ColorEdit4("Color",ref color))
                        g.Color=Color.FromArgb(255,(int)(255*Math.Clamp(color.X,0,1)),(int)(255*Math.Clamp(color.Y,0,1)),(int)(255*Math.Clamp(color.Z,0,1))).ToArgb();
                    if(ImGui.BeginTabBar("##roles",ImGuiTabBarFlags.None))
                    {
                        for(int role=0;role<3;role++)
                        {
                            int n=g.Rules.Count(x=>x.Role==role);
                            if(!ImGui.BeginTabItem($"{tabs[role]} ({n})###{role}"))continue;
                            if(role==0)g.Matches=Number("Minimum matches",g.Matches,1,Math.Max(1,n));
                            if(role==1)g.Required=Number("Minimum required",g.Required,1,Math.Max(1,n));
                            if(role==2)ImGui.TextWrapped("Any matching exclusion blocks this group.");
                            DrawList(g,role);
                            ImGui.EndTabItem();
                        }
                        ImGui.EndTabBar();
                    }
                    if(!g.Rules.Any(r=>r.Role<2))ImGui.TextWrapped("Select at least one Match or Required stat.");
                    foreach(var r in g.Rules)
                        ImGui.TextWrapped($"{tabs[r.Role]}   {r.Stat.Replace("%","%%")}   >= {r.Min}"+(r.Max.HasValue?$"   <= {r.Max}":""));
                    if(confirm==g.Id)
                    {
                        if(ImGui.Button("Confirm delete")){Groups.Remove(g);confirm="";}
                        ImGui.SameLine();
                        if(ImGui.Button("Cancel"))confirm="";
                    }
                    else if(ImGui.Button("Delete group"))confirm=g.Id;
                    ImGui.TreePop();
                }
                ImGui.PopID();
            }
        }
        if(ImGui.CollapsingHeader("Debug  /  Detected equipment",ImGuiTreeNodeFlags.None))
        {
            ImGui.Text($"Selected: {rows.Count(InScope)}    All identified: {rows.Count}    Unidentified: {hidden}");
            if(error!="")ImGui.TextWrapped(error);
            foreach(var row in rows.Where(InScope))
            {
                ImGui.Separator();
                ImGui.TextWrapped($"{row.Type} / {row.Base}   ({row.Box.Left:0}, {row.Box.Top:0})");
                ImGui.TextWrapped(string.Join("  |  ",row.Values.Where(x=>x.Value!=0 && !x.Key.StartsWith("Raw / ")).Select(x=>$"{x.Key}: {x.Value}")).Replace("%","%%"));
                if(row.Rating!=null)ImGui.TextWrapped((row.Rating.Label+" "+row.Rating.Points+"  "+row.Rating.Detail).Replace("%","%%"));
                ImGui.TextWrapped(("Raw: "+row.Raw).Replace("%","%%"));
            }
        }
    }
    private void DrawList(Group g,int role)
    {
        string key=g.Id+role;
        string search=searches.GetValueOrDefault(key,"");
        if(ImGui.InputText("Search##"+role,ref search,96))searches[key]=search;
        if(ImGui.BeginChild("##list"+role,new Vector2(0,255),ImGuiChildFlags.Borders))
        {
            var raw=learned.Where(x=>selected=="All equipment" || x.Key==selected).SelectMany(x=>x.Value);
            var stats=Gear.Suggested(selected).Concat(raw).Concat(g.Rules.Select(r=>r.Stat)).Distinct().ToArray();
            foreach(var stat in stats)
            {
                if(!stat.Contains(search,StringComparison.OrdinalIgnoreCase))continue;
                ImGui.PushID(stat);
                var r=g.Rules.FirstOrDefault(x=>x.Stat==stat);
                bool on=r!=null && r.Role==role;
                if(ImGui.Checkbox(stat,ref on))
                {
                    if(on)
                    {
                        if(r==null){r=new Rule{Stat=stat};g.Rules.Add(r);}
                        r.Role=role;
                    }
                    else g.Rules.Remove(r);
                    g.Matches=Math.Clamp(g.Matches,1,Math.Max(1,g.Rules.Count(x=>x.Role==0)));
                    g.Required=Math.Clamp(g.Required,1,Math.Max(1,g.Rules.Count(x=>x.Role==1)));
                }
                if(on)
                {
                    r.Min=Number("Min",r.Min,-1000,100000);
                    ImGui.SameLine();
                    if(Check("Max",r.Max.HasValue))
                    {
                        ImGui.SameLine();
                        r.Max=Number("##limit",r.Max??r.Min,r.Min,100000);
                    }
                    else r.Max=null;
                }
                else if(r!=null && r.Role!=role){ImGui.SameLine();ImGui.TextDisabled("Move from "+tabs[r.Role]);}
                ImGui.PopID();
            }
        }
        ImGui.EndChild();
    }
}
