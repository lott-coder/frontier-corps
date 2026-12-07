using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static Frontier.CorpsDesk;

namespace Frontier
{
    public sealed partial class FrontierGame : MonoBehaviour
    {
        private CorpsDesk ui;
        private AudioSource audioPlayer;
        private readonly Dictionary<string,AudioClip> clips=new Dictionary<string,AudioClip>();
        public CorpsCampaign Corps {get;private set;}
        public Operation[] Orders {get;private set;}
        public Engagement Battle {get;private set;}
        public Battlefield Map {get;private set;}
        private int inspected,rosterPage;
        private string notice="";
        private Counter selected;
        private RectTransform modal;
        private enum Page { Title,Staff,Roster,Field,Summary,Settings,Manual }
        private Page page;
        private void Awake()
        {
            var cameraObj=new GameObject("Desk camera",typeof(Camera),typeof(AudioListener));cameraObj.transform.SetParent(transform,false);
            var cam=cameraObj.GetComponent<Camera>();cam.clearFlags=CameraClearFlags.SolidColor;cam.cullingMask=0;cam.backgroundColor=Ink;
            audioPlayer=gameObject.AddComponent<AudioSource>();audioPlayer.playOnAwake=false;audioPlayer.volume=.4f;
            LoadPreferences();ui=new CorpsDesk(transform);Orders=Frontier.Orders.All;Corps=CorpsSave.Load();
            inspected=Math.Min(Corps.completed,Orders.Length-1);Title();
        }
        private void Sound(string name)
        {
            if(!clips.TryGetValue(name,out var clip))clips[name]=clip=Resources.Load<AudioClip>("CorpsSound/"+name);
            if(clip)audioPlayer.PlayOneShot(clip);
        }
        private void OnDestroy(){Map?.Dispose();}
        private void Update()
        {
            if(!Input.GetKeyDown(KeyCode.Escape))return;
            if(modal!=null){Dismiss();return;}
            if(page==Page.Field && Battle.State==BattleState.Player)PauseOrders();
            else if(page==Page.Manual||page==Page.Settings)backPage?.Invoke();
            else if(page==Page.Staff)Title();
            else if(page==Page.Roster)Staff();
        }
        private void Frame(Page next)
        {
            page=next;PlayScore(next==Page.Field || (Battle!=null && (next==Page.Settings||next==Page.Manual)));CorpsDesk.Clear(ui.Root);modal=null;ui.Fill(ui.Root,"Base",0,0,1440,810,Ink);
        }
        private void Header(string subtitle,bool tabs)
        {
            var r=ui.Root;ui.Fill(r,"Accent",31,24,5,42,Gold);
            ui.Text(r,"边境战团",49,10,200,65,40,White);
            ui.Text(r,subtitle,245,19,372,49,21,Sub);
            if(tabs)
            {
                ui.Button(r,"Staff","作战室",645,20,145,47,()=>{notice="";Staff();},page==Page.Staff);
                ui.Button(r,"Roster","编制与整备",802,20,170,47,()=>{notice="";Roster();},page==Page.Roster);
                ui.Pic(r,"Money",1053,25,39,36,true);
                ui.Text(r,Corps.credits+" 军费",1100,18,145,48,26,Gold);
                ui.Button(r,"TitleMenu","主菜单",1255,20,153,47,Title);
            }
            ui.Fill(r,"Rule",32,78,1376,2,new Color32(105,110,94,255));
        }
        private void Dismiss(){if(!modal)return;modal.gameObject.SetActive(false);Destroy(modal.gameObject);modal=null;}
        private void Confirm(string title,string body,string yes,Action commit)
        {
            Dismiss();var shade=ui.Fill(ui.Root,"Confirmation",0,0,1440,810,new Color(0,0,0,.75f));shade.raycastTarget=true;modal=shade.rectTransform;
            var box=ui.Pic(modal,"PaperPanel",387,244,666,316).rectTransform;
            ui.Text(box,title,35,25,598,53,35,Gold);ui.Text(box,body,35,92,596,88,24,White);
            ui.Button(box,"Cancel","取消",35,214,280,59,Dismiss);
            ui.Button(box,"Confirm",yes,338,214,290,59,()=>{Dismiss();commit();},true);
        }
        private void Staff()
        {
            Frame(Page.Staff);Header("边境远征  /  战役司令部",true);var r=ui.Root;
            int chapter=inspected/3;
            for(int i=0;i<2;i++)
            {
                int ch=i;ui.Button(r,"Chapter"+i,"第 "+(i+1)+" 章   "+ChapterNames[i],32+i*237,99,225,51,()=>{
                    inspected=Mathf.Clamp(Corps.completed,ch*3,ch*3+2);notice="";Staff();},chapter==i);
            }
            ui.Text(r,"战役进度  "+Corps.completed+" / "+Orders.Length,535,100,309,49,22,Sub,TextAnchor.MiddleRight);
            var frame=ui.Fill(r,"Operations map",32,165,812,486,new Color32(145,133,96,255)).rectTransform;
            ui.Pic(frame,"Theater"+(chapter+1),3,3,806,480);
            int[] mx=chapter==0?new[]{67,314,542}:new[]{57,312,562};
            int[] my=chapter==0?new[]{359,242,144}:new[]{143,283,218};
            for(int i=0;i<3;i++)
            {
                int n=chapter*3+i;string tag=n<Corps.completed?"已通关":n==Corps.completed?"当前":"未解锁";
                ui.Button(frame,"Order"+n,tag+"  "+Orders[n].title,mx[i],my[i],191,47,()=>{inspected=n;notice="";Staff();},inspected==n);
            }
            var c=ui.Pic(r,"PaperPanel",866,97,541,554).rectTransform;
            var op=Orders[inspected];
            ui.Pic(c,"Order"+(inspected+1),23,25,155,199,true);
            ui.Text(c,"行动 0"+(inspected+1),198,45,290,38,24,Gold);
            ui.Text(c,op.title,196,94,316,60,39,White);ui.Text(c,op.region,198,163,318,43,21,Sub);
            ui.Fill(c,"Rule",25,235,487,1,Sub);
            ui.Text(c,op.brief,26,253,489,108,24,White);
            ui.Text(c,"目标   "+op.Objective,26,371,489,40,22,Gold);
            var record=Corps.Record(inspected);
            string conditions=inspected<Corps.completed ? "最佳  "+(record.stars>0?record.stars+" 星   /   "+record.bestRound+" 回合":"旧档已通关，可重演评星") :
                "时限  "+op.limit+" 回合    报酬  "+op.pay+" 军费";
            ui.Text(c,conditions,26,419,489,37,20,Sub);
            bool available=inspected<=Corps.completed;
            ui.Button(c,"Deploy",inspected==Corps.completed?"部署出战":available?"重演行动 · 挑战星级":"前序行动尚未完成",26,479,489,56,StartBattle,true,available);
            var strip=ui.Pic(r,"IronPanel",32,672,1374,100).rectTransform;
            ui.Pic(strip,"Advisor",12,3,84,92,true);
            string dispatch=Corps.completed==Orders.Length?"远征完成。可在两个战区重演行动，改善星级与最佳回合。":
                Corps.completed==0?"战团已集结。可先用军费征募炮兵，也可让当前两连直接出发。":"上一战的军费已到账。出击前检查受损连队，选择下一战的三支主力。";
            ui.Text(strip,notice.Length==0?dispatch:notice,111,12,865,75,22,White);
            ui.Button(strip,"OpenRoster","整备部队  →",1043,23,298,56,()=>{notice="";Roster();});
        }
        private void Roster()
        {
            Frame(Page.Roster);Header("战团名册  /  后勤整备",true);var r=ui.Root;
            ui.Text(r,"部队编制",32,100,302,55,37,White);ui.Text(r,"出战 "+Corps.InLine+" / 3 连     ·     军衔随胜利成长",346,109,670,44,22,Sub);
            int slots=2+CombatRules.All.recruitment.Length;
            if(slots>4)
            {
                ui.Button(r,"PreviousRoster","上一页",1060,103,156,47,()=>{rosterPage--;Roster();},false,rosterPage>0);
                ui.Button(r,"NextRoster","下一页",1231,103,170,47,()=>{rosterPage++;Roster();},false,(rosterPage+1)*4<slots);
            }
            for(int i=rosterPage*4;i<Math.Min(rosterPage*4+4,slots);i++)
            {
                int x=32+(i%4)*347;var c=ui.Pic(r,"PaperPanel",x,181,332,462).rectTransform;
                if(i>=Corps.roster.Count)
                {
                    var hire=CombatRules.Unit(CombatRules.All.recruitment[i-2]);bool next=i==Corps.roster.Count;ui.Text(c,"预备编制",20,20,290,46,29,Sub);
                    ui.Pic(c,hire.art,40,80,250,170,true).color=new Color(.65f,.65f,.65f,.73f);
                    ui.Text(c,hire.name+"连",15,270,302,42,24,White,TextAnchor.MiddleCenter);
                    ui.Button(c,"Recruit"+i,"招募 · "+CombatRules.All.recruitPrice+" 军费",18,369,296,63,()=>{if(Corps.Recruit()){CorpsSave.Write(Corps);notice="新连队已加入编制。";Sound("level_start");Roster();}},true,next&&Corps.credits>=CombatRules.All.recruitPrice);
                    continue;
                }
                var p=Corps.roster[i];ui.Text(c,p.CallSign+"  /  "+p.Type.name,17,16,300,48,26,White);
                ui.Text(c,"军衔 "+p.Rank+"    "+p.Type.role,18,66,295,32,19,Gold);
                ui.Pic(c,p.Type.art,30,104,272,140,true);
                ui.Hit(Rect(c,"Dossier"+p.id,16,15,300,227),()=>Dossier(p));
                ui.Text(c,"耐久  "+p.hp+" / "+p.MaxHp+"     战功  "+p.xp,18,247,297,46,22,White);
                ui.Button(c,"Repair"+p.id,p.hp==p.MaxHp?"耐久完好":"整修 · "+Corps.RepairPrice(p)+" 军费",18,295,296,40,()=>{
                    if(Corps.Repair(p)){CorpsSave.Write(Corps);notice=p.CallSign+" 整修完成。";Sound("supply_get");Roster();}},false,p.hp<p.MaxHp&&Corps.credits>=Corps.RepairPrice(p));
                string kit=p.kit==1?"行军引擎":p.kit==2?"加强装甲":"未改装";
                ui.Button(c,"Refit"+p.id,p.Rank==0?"晋升后开放改装":kit+"  /  改装",18,346,296,43,()=>RefitMenu(p),false,p.Rank>0);
                ui.Button(c,"Reserve"+p.id,p.deployed?"已编入 · 转预备":"预备队 · 编入",18,400,296,45,()=>{
                    if(Corps.Toggle(p)){CorpsSave.Write(Corps);notice="出战名单已保存。";Roster();}},p.deployed,p.deployed?Corps.InLine>1:Corps.InLine<3);
            }
            ui.Text(r,notice.Length>0?notice:"点选单位图像可查阅兵种特性与技能。出战上限三连，战后可整修或改装。",36,676,939,78,23,Sub);
            ui.Button(r,"BackStaff","返回作战室",1062,686,342,62,()=>{notice="";Staff();},true);
        }
        private void Dossier(Platoon p)
        {
            Dismiss();var veil=ui.Fill(ui.Root,"Unit dossier",0,0,1440,810,new Color(0,0,0,.8f));veil.raycastTarget=true;modal=veil.rectTransform;
            var c=ui.Pic(modal,"PaperPanel",305,153,830,488).rectTransform;
            ui.Pic(c,p.Type.art,32,93,266,225,true);ui.Text(c,p.CallSign+"  /  "+p.Type.name,32,22,767,60,32,Gold);
            var skill=CombatRules.Skill(p.SkillId);
            ui.Text(c,p.Type.role,326,93,476,47,25,White);
            ui.Text(c,p.Type.trait,326,141,464,66,20,Sub);
            ui.Text(c,skill==null?"运输任务":skill.name+"  /  冷却 "+skill.cooldown+" 回合",326,227,472,47,25,Gold);
            ui.Text(c,skill==null?p.Type.trait:skill.Ratings(p.Rank)+"。"+skill.description,326,277,465,77,20,Sub);
            string other=p.SkillId==p.Type.skill?p.Type.alternate:p.Type.skill;
            var alternative=CombatRules.Skill(other);
            if(alternative!=null)ui.Button(c,"EquipAlternate",p.Rank<1?"军衔 1 解锁换技":"改配 · "+alternative.name,30,397,350,55,()=>{
                if(Corps.Equip(p,other)){CorpsSave.Write(Corps);Dossier(p);}
            },false,p.Rank>=1);
            ui.Button(c,"BackDossier","返回编制",405,397,390,55,Dismiss,true);
        }
        private void RefitMenu(Platoon p)
        {
            Dismiss();
            var veil=ui.Fill(ui.Root,"Workshop",0,0,1440,810,new Color(0,0,0,.75f));veil.raycastTarget=true;modal=veil.rectTransform;
            var card=ui.Pic(modal,"PaperPanel",362,215,716,380).rectTransform;
            ui.Text(card,p.CallSign+"  /  车间改装",31,20,646,61,34,Gold);
            ui.Text(card,"每次换装消耗 45 军费，引擎与装甲只能装备其一。",33,92,644,70,23,White);
            for(int i=1;i<=2;i++)
            {
                int kit=i;
                ui.Button(card,"Fit"+kit,kit==1?"行军引擎 · 机动 +1":"加强装甲 · 耐久 +2",31+(i-1)*333,183,316,62,()=>{
                    if(Corps.Refit(p,kit)){CorpsSave.Write(Corps);Sound("supply_get");notice=p.CallSign+" 换装完成。";Roster();}
                },true,Corps.credits>=45&&p.kit!=kit);
            }
            ui.Button(card,"Cancel","返回整备",195,286,328,55,Dismiss);
        }
        private void Retreat()=>Confirm("撤回作战室","将放弃本次出击与战场续存，返回出发前的编制。","撤回部队",()=>{Corps.sortie=null;CorpsSave.Write(Corps);LeaveBattle();});
        private void ReleaseField(){Map?.Dispose();Map=null;Battle=null;selected=null;}
        private void LeaveBattle(){ReleaseField();inspected=Math.Min(Corps.completed,Orders.Length-1);notice="";Staff();}
    }
}
