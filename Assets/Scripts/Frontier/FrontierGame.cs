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
        private enum Page { Title,Staff,Atlas,Roster,Field,Summary,Settings,Manual,ConquestBrief }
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
        private void OnDestroy()
        {
            Map?.Dispose();
        }
        private void Update()
        {
            if(!Input.GetKeyDown(KeyCode.Escape))return;
            if(modal!=null){Dismiss();return;}
            if(page==Page.Field && Battle.State==BattleState.Player){if(mapPick!=MapPick.None)CancelMapOrder();else PauseOrders();}
            else if(page==Page.ConquestBrief)Staff();
            else if(page==Page.Manual||page==Page.Settings)backPage?.Invoke();
            else if(page==Page.Staff)Title();
            else if(page==Page.Roster || page==Page.Atlas)Staff();
        }
        private void Frame(Page next)
        {
            page=next;
            PlayScore(next==Page.Field || (Battle!=null && (next==Page.Settings||next==Page.Manual)));
            CorpsDesk.Clear(ui.Root);
            modal=null;
            string surround=next==Page.Title?"Frontispiece":next==Page.Field?"PaperPanel":"SituationRoom";
            Color tint=next==Page.Title || next==Page.Staff?Color.white:new Color(.50f,.53f,.48f);
            ui.Backdrop(surround,tint);
        }
        private void Header(string subtitle,bool showRosterControls)
        {
            var r=ui.Root;
            ui.Fill(r,"Header band",0,0,1440,82,new Color32(26,32,29,234));
            ui.Pic(r,"CorpsSeal",34,12,58,58,true);
            ui.Text(r,subtitle,110,13,662,54,28,White);
            if(showRosterControls)
            {
                ui.Pic(r,"Money",927,24,39,35,true);
                ui.Text(r,Corps.credits+" 军费",974,17,175,49,23,Gold);
                ui.Link(r,"BackStaff","返回司令部",1208,14,189,53,()=>{notice="";Staff();});
            }
            ui.Fill(r,"Brass rule",34,80,1372,2,new Color32(165,142,99,220));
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
            inspected=Mathf.Min(Corps.completed,Orders.Length-1);
            Frame(Page.Staff);
            var r=ui.Root;
            var op=Orders[inspected];
            ui.Pic(r,"CorpsSeal",68,61,71,71,true);
            ui.Text(r,"F R O N T I E R   C O R P S",159,77,455,39,22,Gold,TextAnchor.MiddleLeft,true);
            ui.Link(r,"TitleMenu","返回标题",1222,61,150,54,Title);
            ui.Heading(r,"战团司令部",66,173,500,99,63,White);
            ui.Text(r,ChapterNames[inspected/3]+"    /    已完成 "+Corps.completed+" 项行动",73,286,500,46,24,Sub);
            ui.Fill(r,"Rule",73,363,389,2,Gold);
            ui.Button(r,"CampaignMap","展开战区地图",73,400,385,71,Atlas,true);
            ui.Button(r,"Roster","部队编制与整备",73,491,385,63,()=>{notice="";Roster();});
            ui.Button(r,"ConquestEntry","大战场 · 征服",73,571,385,63,ConquestBriefing);
            ui.Pic(r,"Money",75,665,39,36,true);
            ui.Text(r,Corps.credits+" 军费",127,655,151,53,23,Gold);
            ui.Text(r,"出战  "+Corps.InLine+" / 3 连",274,655,225,53,22,White);
            if(notice.Length>0)ui.Text(r,notice,73,709,455,75,21,Sub);

            var folder=ui.Pic(r,"DispatchFolder",520,148,862,588).rectTransform;
            var paper=Rect(folder,"Active dispatch",334,71,391,464);
            ui.Text(paper,"作  战  命  令",0,0,252,39,26,Rust);
            ui.Text(paper,(inspected+1).ToString("00")+" / "+Orders.Length.ToString("00"),259,0,123,39,22,Print,TextAnchor.MiddleRight,true);
            ui.Fill(paper,"Ink rule",0,52,382,2,Print);
            ui.Heading(paper,op.title,0,65,382,58,42,Print);
            ui.Text(paper,op.region,2,128,377,36,22,Print);
            ui.Pic(paper,"DispatchPhoto"+(inspected+1),0,181,382,122);
            ui.Text(paper,"目标   "+op.Objective,1,320,382,57,22,Print);
            ui.Button(paper,"Deploy",inspected<Corps.completed?"重演行动":"部署出战",0,401,382,60,StartBattle,true,inspected<=Corps.completed);
        }

        private static readonly Vector2[] MapStops={
            new Vector2(224,547),new Vector2(523,382),new Vector2(815,248),
            new Vector2(308,321),new Vector2(509,405),new Vector2(747,482)
        };

        private void Atlas()
        {
            Frame(Page.Atlas);
            var r=ui.Root;
            int chapter=inspected/3;
            ui.Pic(r,"Theater"+(chapter+1),0,0,1440,810);
            ui.Fill(r,"Map binding",0,0,1440,94,new Color32(33,40,35,247));
            ui.Pic(r,"CorpsSeal",32,17,58,58,true);
            ui.Heading(r,"战区地图",108,15,207,59,37,White);
            for(int i=0;i<ChapterNames.Length;i++)
            {
                int ch=i;
                ui.Button(r,"Chapter"+i,ChapterNames[i],421+i*212,19,198,54,()=>{
                    inspected=Mathf.Clamp(Corps.completed,ch*3,ch*3+2);Atlas();
                },chapter==i);
            }
            ui.Link(r,"BackStaff","返回司令部",1204,19,188,54,Staff);
            for(int i=chapter*3;i<chapter*3+3;i++)DrawMapStop(i);
            var card=ui.Pic(r,"DispatchPaper",1000,133,392,597).rectTransform;
            var op=Orders[inspected];
            ui.Text(card,"第 "+(inspected+1).ToString("00")+" 号行动令",26,21,286,40,22,Rust);
            ui.Fill(card,"Ink rule",26,71,340,2,Print);
            ui.Heading(card,op.title,26,85,341,62,40,Print);
            ui.Text(card,op.region,27,152,338,35,20,Print);
            ui.Pic(card,"DispatchPhoto"+(inspected+1),26,205,340,108);
            ui.Text(card,op.brief,27,329,338,96,20,Print,TextAnchor.UpperLeft);
            ui.Text(card,"目标   "+op.Objective,27,425,340,39,20,Rust);
            var record=Corps.Record(inspected);
            bool cleared=inspected<Corps.completed;
            string terms=cleared?(record.stars>0?"最佳  "+record.stars+" 星   /   "+record.bestRound+" 回合":"已通关，可重演评星"):
                "时限  "+op.limit+" 回合      军费  +"+op.pay;
            ui.Text(card,terms,27,476,340,36,19,Print);
            bool available=inspected<=Corps.completed;
            ui.Button(card,"Deploy",available?(cleared?"重演行动":"部署出战"):"前序行动尚未完成",26,526,340,51,StartBattle,true,available);

            ui.Fill(r,"Map caption",45,699,422,73,new Color32(37,42,35,235));
            ui.Text(r,chapter==0?"西境行军图":"北线交通图",64,706,264,55,29,White);
            ui.Text(r,Mathf.Clamp(Corps.completed-chapter*3,0,3)+" / 3  完成",300,709,150,50,19,Gold,TextAnchor.MiddleRight);
        }

        private void DrawMapStop(int stage)
        {
            var point=MapStops[stage];
            bool active=stage==inspected;
            bool open=stage<=Corps.completed;
            var hit=Rect(ui.Root,"Order"+stage,point.x-36,point.y-32,168,75);
            var marker=ui.Pic(hit,"CorpsSeal",1,0,65,65,true);
            marker.color=open?Color.white:new Color(.60f,.61f,.57f);
            var tag=ui.Fill(hit,"Map label",57,4,111,40,active?Rust:Ink);
            ui.Text(hit,Orders[stage].title,57,4,110,40,20,White,TextAnchor.MiddleCenter);
            ui.Fill(hit,"Status label",57,44,111,24,new Color32(223,210,173,238));
            ui.Text(hit,stage<Corps.completed?"已通关":open?"当前行动":"未解锁",57,44,111,24,16,Print,TextAnchor.MiddleCenter);
            var button=ui.Hit(hit,()=>{inspected=stage;Atlas();});
            button.targetGraphic=tag;
        }
        private void Roster()
        {
            Frame(Page.Roster);
            Header("后勤处   /   战团名册",true);
            var r=ui.Root;
            int slots=2+CombatRules.All.recruitment.Length;
            var sheet=ui.Pic(r,"DispatchPaper",49,111,1342,591).rectTransform;
            ui.Heading(sheet,"部队编制",35,17,343,66,42,Print);
            ui.Text(sheet,"出战   "+Corps.InLine+" / 3 连",367,27,315,50,23,Rust);
            if(slots>4)
            {
                ui.Button(sheet,"PreviousRoster","上一页",986,25,137,45,()=>{rosterPage--;Roster();},false,rosterPage>0);
                ui.Button(sheet,"NextRoster","下一页",1142,25,138,45,()=>{rosterPage++;Roster();},false,(rosterPage+1)*4<slots);
            }
            var labels=ui.Fill(sheet,"Ledger headings",35,90,1272,40,Panel).rectTransform;
            ui.Text(labels,"连队档案",17,0,290,40,19,White);
            ui.Text(labels,"服役状态",410,0,177,40,19,White);
            ui.Text(labels,"耐久 / 战功",596,0,226,40,19,White);
            ui.Text(labels,"整修与调遣",861,0,335,40,19,White);
            for(int i=rosterPage*4;i<Math.Min(rosterPage*4+4,slots);i++)
            {
                var row=Rect(sheet,"Roster entry "+(i+1),35,133+(i%4)*109,1272,108);
                ui.Fill(row,"Ledger rule",0,107,1272,1,new Color32(142,128,101,255));
                if(i>=Corps.roster.Count)
                {
                    var hire=CombatRules.Unit(CombatRules.All.recruitment[i-2]);
                    int cost=CombatRules.All.recruitPrice;
                    bool next=i==Corps.roster.Count;
                    ui.Pic(row,hire.art,12,8,140,88,true).color=new Color(.65f,.65f,.60f,.83f);
                    ui.Text(row,hire.name,165,13,232,43,27,Print);
                    ui.Text(row,hire.role,166,59,220,36,19,Print);
                    ui.Text(row,"待征募",410,27,171,50,23,Print);
                    ui.Text(row,"满编耐久   "+hire.hp,595,27,239,50,20,Print);
                    ui.Button(row,"Recruit"+i,next?"征募 · "+cost+" 军费":"前一连队入编后开放",864,25,387,55,()=>{
                        if(Corps.Recruit()){CorpsSave.Write(Corps);notice="新连队已加入编制。";Sound("level_start");Roster();}
                    },true,next&&Corps.credits>=cost);
                    continue;
                }
                var p=Corps.roster[i];
                ui.Pic(row,p.Type.art,12,6,140,94,true);
                ui.Heading(row,p.Type.name,165,9,238,44,28,Print);
                ui.Text(row,p.CallSign+"   /   "+p.Type.role,166,55,240,40,19,Print);
                ui.Hit(Rect(row,"Dossier"+p.id,0,0,400,106),()=>Dossier(p));
                ui.Text(row,p.deployed?"已编入纵队":"预备队",410,11,178,44,23,p.deployed?Rust:Print);
                ui.Text(row,"军衔  "+p.Rank,411,56,171,35,19,Print);
                ui.Text(row,p.hp+" / "+p.MaxHp,595,10,178,36,24,Print);
                ui.Fill(row,"Durability track",596,48,154,5,new Color32(154,142,114,255));
                ui.Fill(row,"Durability",596,48,154f*p.hp/p.MaxHp,5,Panel);
                ui.Text(row,"战功  "+p.xp,596,58,204,30,18,Print);
                int price=Corps.RepairPrice(p);
                ui.Button(row,"Repair"+p.id,price==0?"耐久完好":"整修 · "+price,837,9,188,41,()=>{
                    if(Corps.Repair(p)){CorpsSave.Write(Corps);notice=p.CallSign+" 整修完成。";Sound("supply_get");Roster();}
                },false,price>0 && Corps.credits>=price);
                string kit=p.kit==1?"行军引擎":p.kit==2?"加强装甲":"车间改装";
                ui.Button(row,"Refit"+p.id,p.Rank==0?"晋升后改装":kit,837,58,188,40,()=>RefitMenu(p),false,p.Rank>0);
                ui.Button(row,"Reserve"+p.id,p.deployed?"转预备队":"编入纵队",1045,25,206,55,()=>{
                    if(Corps.Toggle(p)){CorpsSave.Write(Corps);notice="出战名单已保存。";Roster();}
                },!p.deployed,p.deployed?Corps.InLine>1:Corps.InLine<3);
            }
            ui.Text(r,notice.Length>0?notice:"点选连队可查阅兵种档案。",57,718,923,61,22,Sub);
            ui.Button(r,"RosterMap","展开战区地图",1048,720,334,58,Atlas,true);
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
        private void Retreat()=>Confirm("撤回司令部","将放弃本次出击与战场续存，返回出发前的编制。","撤回部队",()=>{if(Battle.Conquest!=null)ConquestSave.Clear();else{Corps.sortie=null;CorpsSave.Write(Corps);}LeaveBattle();});
        private void ReleaseField(){Map?.Dispose();Map=null;Battle=null;selected=null;}
        private void LeaveBattle(){if(Battle?.Conquest!=null && (Battle.State==BattleState.Won||Battle.State==BattleState.Lost))ConquestSave.Clear();ReleaseField();inspected=Math.Min(Corps.completed,Orders.Length-1);notice="";Staff();}
    }
}
