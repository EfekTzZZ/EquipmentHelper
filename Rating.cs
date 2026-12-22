using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
namespace EquipmentHelper;

internal record Basis(string category,string pool,int base_bonus,bool special);
internal record Profile(int cap,Dictionary<string,int> weights,Dictionary<string,string> roles);
internal record Roll(int min,int max);
internal record Affix(string family,string side,string[] groups,Roll[] ranges,int level);
internal record Policy(double[] tier,string[] links,int magic,int check,int rare,int rare_high,int rare_craft,int utility,int jewel_rare,int jewel_magic);
internal record Result(string Label,int Points,string Detail)
{
    internal bool Quality {get;init;}
    internal bool Visible(bool qualityOnly,bool checks,bool review) =>
        qualityOnly ? Quality : Label switch {
            "CHECK"=>checks,"REVIEW"=>review,"LOW"=>false,_=>true
        };
    internal static Result Review(string reason)=>new("REVIEW",0,reason);
}
internal record Rating(string export,Policy policy,Dictionary<string,Basis> bases,
    Dictionary<string,Profile> classes,Dictionary<string,Dictionary<string,int?>> pools,Dictionary<string,Affix> mods)
{
    public static Rating Load(){
        using var s=typeof(Rating).Assembly.GetManifestResourceStream("Ratings.json");
        var db=JsonSerializer.Deserialize<Rating>(s);
        db.AddVerifiedSpecialMods();
        return db;
    }
    // Verified Abyss affix IDs, ranges and groups from PoB2 ModVeiled.lua.
    // These are not in the normal spawn pools. Keep them separate from the
    // regular export and never infer a high tier from a display name.
    private void AddVerifiedSpecialMods()
    {
        string[] armourJewellery={"Boots","Gloves","Helmets","Body Armours","Rings","Amulets","Belts"};
        void Add(string id,string family,string side,int min,int max,int weight,string role,string[] cats){
            mods[id]=new Affix(family,side,new[]{family},new[]{new Roll(min,max)},65);
            foreach(string cat in cats){
                if(!classes.TryGetValue(cat,out var profile))continue;
                profile.weights[family]=weight;
                profile.roles[family]=role;
                foreach(string pool in bases.Values.Where(b=>b.category==cat).Select(b=>b.pool).Distinct())
                    pools[pool][id]=1;
            }
        }
        foreach(var (boss,element) in new[]{("Amanamu","Fire"),("Kurgal","Cold"),("Ulaman","Lightning")})
            Add("AbyssModArmourJewellery"+boss+"Suffix"+element+"ChaosResistance",
                element+"AndChaosDamageResistance","suffix",13,17,96,"res",armourJewellery);
        foreach(var (boss,attrs) in new[]{("Ulaman","StrengthAndDexterity"),("Amanamu","StrengthAndIntelligence"),("Kurgal","DexterityAndIntelligence")})
            Add("AbyssModArmourJewellery"+boss+"Suffix"+attrs,
                attrs,"suffix",9,15,74,"other",armourJewellery);
        Add("AbyssModRingAmuletUlamanSuffixSkillSpeed","IncreasedSkillSpeed","suffix",3,6,90,"aps",new[]{"Rings","Amulets"});
        Add("AbyssModAmuletUlamanSuffixGlobalLevelOfSkillGems","GlobalSkillGemLevel","suffix",1,1,118,"level",new[]{"Amulets"});
        Add("AbyssModAmuletAmanamuPrefixGlobalDefences","AllDefences","prefix",15,25,85,"def",new[]{"Amulets"});
        Add("AbyssModAmuletKurgalSuffixQualityofAllSkills","GlobalSkillGemQuality","suffix",3,5,85,"other",new[]{"Amulets"});
    }
    public Result Score(string path,int level,bool magic,Dictionary<string,int[]> input,bool locked,int mode)
    {
        if(!bases.TryGetValue(path,out var a))return Result.Review("Unknown base: "+path);
        if(level<1||level>100||input.Count==0)return Result.Review("Missing level or explicit modifiers");
        var cl=classes[a.category];var pool=pools[a.pool];
        int cap=magic?1:cl.cap;
        if(!magic && cap==1)return Result.Review("Magic only");
        int qualityMods=0; bool speed=false;
        int pre=0,suf=0,sum=0,best=0,strong=0,links=0,unknown=0;
        if(input.Count>2*cap)return Result.Review("Unexpected affix count");
        var seen=new HashSet<string>();var good=new List<string>();var lines=new List<string>();
        double scale=mode==0?.88:mode==2?1.12:1;
        foreach(var (id,values) in input){
            if(!pool.TryGetValue(id,out var tier)){
                // Count every unknown affix in the quality denominator; no points.
                unknown++;
                lines.Add("Unrated affix: "+id+" (+0)");
                continue;
            }
            var m=mods[id];
            if(m.level>level||m.groups.Any(x=>!seen.Add(x)))return Result.Review("Level or group conflict: "+id);
            if(m.side=="prefix")pre++;else suf++;
            if(pre>cap||suf>cap)return Result.Review("Unexpected affix count");
            int n=m.ranges.Length;
            if(values!=null && (values.Length<n || values.Skip(n).Any(x=>x!=0)))return Result.Review("Roll count: "+id);
            double frac=0;int variable=0;
            for(int i=0;i<n;i++){
                var r=m.ranges[i];int lo=Math.Min(r.min,r.max),hi=Math.Max(r.min,r.max);
                int x=values==null?lo:values[i];
                if(x<lo||x>hi)return Result.Review($"Outside range: {id} ({x})");
                if(lo==hi)continue;
                variable++;
                frac+=values==null?.5:(hi<=0?hi-x:x-lo)/(double)(hi-lo);
            }
            double roll=variable==0?1:frac/variable;
            int pts=(int)Math.Round(cl.weights[m.family]*policy.tier[Math.Min((tier??1)-1,5)]*(1-(1-roll)*(tier==null?.34:.12)));
            // Never count base or synergy points as a qualifying affix.
            if((tier==null || tier<=2) && cl.weights[m.family]>=75 && pts>=65){
                qualityMods++;
                if(m.family=="MovementVelocity")speed=true;
            }
            sum+=pts;best=Math.Max(best,pts);
            if(pts>=65*scale)strong++;
            if(pts>=55){
                var role=cl.roles[m.family];
                foreach(var other in good)if(policy.links.Contains(role+" "+other)||policy.links.Contains(other+" "+role))links++;
                good.Add(role);
            }
            lines.Add($"{(tier.HasValue?"T"+tier:"-")} {id} [{(values==null?"mid":string.Join(",",values.Take(n)))}]  +{pts}");
        }
        int bonus=Math.Min(links,2)*14,total=sum+bonus+a.base_bonus;
        bool craft=!locked&&!a.special&&unknown==0,jewel=a.category=="Jewels";
        string label=best>=policy.check*scale||strong>=2||total>=150*scale?"CHECK":"LOW";
        if(magic){
            if(cl.cap==1){
                if(total>=policy.utility*scale&&strong==2)label="PRICE_CHECK";
            }else if(strong==2&&total>=(jewel?policy.jewel_magic:policy.magic)*scale)label=craft?"CRAFT":"CHECK";
            else if(best>=100*scale)label="CHECK";
        }else if(strong>=3&&total>=(jewel?policy.jewel_rare:policy.rare)*scale)
            label=total>=policy.rare_high*scale?"HIGH_CHECK":"PRICE_CHECK";
        else if(strong>=2&&total>=policy.rare_craft*scale&&input.Count<2*cap&&craft)label="CRAFT";
        if(label!="LOW"&&((jewel&&links==0)||(a.category=="Boots"&&!good.Contains("speed")&&(magic||pre>=cap))))label="CHECK";
        lines.Add($"Base +{a.base_bonus}   Synergy +{bonus}   P {pre}/{cap}   S {suf}/{cap}");
        if(!craft)lines.Add("Craft disabled: unknown affix, special, mirrored or corrupted");
        int required=magic?2:Math.Max(3,(2*input.Count+2)/3);
        bool quality=(label is "CRAFT" or "PRICE_CHECK" or "HIGH_CHECK")
            && qualityMods>=required && (a.category!="Boots" || speed);
        lines.Add($"Qualifying affixes {qualityMods}/{required}");
        if(unknown>0){
            lines.Add($"Unrated affixes: {unknown} (counted, no points)");
            // Do not surface low-confidence items in quality-only mode.
            // Strong known affixes can still justify a price check on a Rare.
            if(!quality || magic)label="REVIEW";
            quality=quality&&!magic;
        }
        return new(label,total,string.Join("\n",lines)){Quality=quality};
    }
}
