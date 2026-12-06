using System;
using System.Collections.Generic;
using System.Linq;

namespace Breach {
 public enum Card { Inject, Reroute, Buffer, ZeroDay, Firewall, Overflow }
 public static class Cards {
  public static readonly string[] Names={"코드 주입","라우팅 변경","버퍼 적재","제로데이","방화벽","버퍼 오버플로"};
  public static readonly string[] English={"INJECT","REROUTE","BUFFER","ZERO-DAY","FIREWALL","OVERFLOW"};
  public static readonly string[] Description={"채널 하나를 공격합니다.\n같은 채널에 겹쳐 내면 세기가 더해집니다.","가로줄을 놓거나 부숩니다.\n패킷이 지나는 길이 바뀝니다.","카드를 1장 뽑습니다.\n이 카드로 뽑은 카드는 이번 턴 기본 코드 주입으로 바꿀 수 없습니다.","권한 상승 - 코드 주입\n선택한 채널의 공격은 충돌하면 양쪽 다 사라집니다.\n내 채널이나 상대 채널을 고를 수 있습니다.","권한 상승 - 라우팅 변경\n채널 하나를 이번 턴 막습니다.\n그 채널에서 나가거나 들어오는 패킷은\n양쪽 다 사라집니다.","권한 상승 - 버퍼 적재\n손패를 모두 버립니다.\n다음 드로우에 기본 매수와 버린 카드 수 + 1장을 뽑습니다."};
  public static bool Enhanced(Card c){return c>=Card.ZeroDay;}
 }
 public struct Secret {public int Owner,Target;public Card Card;public Secret(int owner,Card card,int target){Owner=owner;Card=card;Target=target;}}
 public struct Cell {public int Row,Lane;public Cell(int row,int lane){Row=row;Lane=lane;}}
 // Packet marks attacks originating from a channel selected by Zero-Day; any opposing collision destroys both packets.
 public class Packet {public int Owner,Start,End,Power,Initial;public bool ZeroDay,Blocked;public List<Cell> Cells=new List<Cell>();}
 public class Resolution {public List<Packet> Packets=new List<Packet>();public List<Secret> Revealed=new List<Secret>();public List<string> Events=new List<string>();public int[,] Before;}
 public sealed class Battle {
  public int[,] Health=new int[2,3],Power=new int[2,3];
  public bool[,] ZeroDayTargets=new bool[2,3];public bool[] Walls=new bool[3];
  public int[] PendingOverflowDraws={0,0};
  public int[] Rungs={-1,-1,-1},RungOwners={-1,-1,-1},RungRiders={-1,-1,-1};public int LastRemovedRider=-1;
  // Color bridge (2026-11-21): a REROUTE target is slot + 6*color. Slot 0..5 = row*2+edge.
  // Color 0 blue = only the placer rides it, 1 red = only the opponent, 2 yellow = both.
  public const int Mine=0,Theirs=1,Both=2;
  public static int Slot(int target){return target%6;}
  public static int Color(int target){return target/6;}
  public static int RungTarget(int slot,int color){return slot+6*color;}
  public static int ZeroDayTarget(int player,int targetOwner,int channel){return (targetOwner==player?0:3)+channel;}
  public static int ZeroDayTargetOwner(int player,int target){return target<3?player:1-player;}
  public static int ZeroDayTargetChannel(int target){return target%3;}
  public List<Card>[] Hands={new List<Card>(),new List<Card>()};
  public readonly List<bool>[] BufferInjectLocked={new List<bool>(),new List<bool>()};
  public List<Secret> Hidden=new List<Secret>();
  public int Round=1,Attacker,Phase,Winner=-1;public int Actor {get{return Phase==0?Attacker:1-Attacker;}}
  public static bool IsDraw(Card c){return c==Card.Buffer||c==Card.Overflow;}
  uint random;readonly List<Snapshot> history=new List<Snapshot>();
  sealed class Snapshot {public int[,] Power;public bool[,] ZeroDayTargets;public int[] PendingOverflowDraws,Rungs,Owners,Riders;public List<Card>[] Hands;public List<bool>[] BufferInjectLocked;public List<Secret> Hidden;public uint Random;}
  public Battle(uint seed,int attacker=-1){random=seed==0?1:seed;Attacker=attacker<0?Next(2):attacker;for(int p=0;p<2;p++){for(int c=0;c<3;c++)Health[p,c]=1;Draw(p,3);Draw(p,1);}SaveAction();}
  public int Next(int max){random^=random<<13;random^=random>>17;random^=random<<5;return (int)(random%(uint)max);}
  // Draw record (week 12 deck view, read only for the rules): every card that actually entered each hand, oldest first.
  public readonly List<Card>[] Drawn={new List<Card>(),new List<Card>()};
  public static readonly int[] Weights={0,5,3,1,1,1};public const int WeightSum=11;
  public void Draw(int player,int count,bool bufferLocked=false){SyncBufferLocks(player);int[] weights=Weights;for(int i=0;i<count&&Hands[player].Count<5;i++){int r=Next(WeightSum);for(int c=0;c<6;c++){r-=weights[c];if(r<0){Hands[player].Add((Card)c);BufferInjectLocked[player].Add(bufferLocked);Drawn[player].Add((Card)c);break;}}}}
  void SyncBufferLocks(int player){while(BufferInjectLocked[player].Count>Hands[player].Count)BufferInjectLocked[player].RemoveAt(BufferInjectLocked[player].Count-1);while(BufferInjectLocked[player].Count<Hands[player].Count)BufferInjectLocked[player].Add(false);}
  public bool IsBufferInjectLocked(int player,int index){if(player<0||player>1||index<0||index>=Hands[player].Count)return false;SyncBufferLocks(player);return BufferInjectLocked[player][index];}
  // Turn start: nothing before this point can be undone. Each Play pushes one step;
  // a draw reveals new cards, so it locks itself and every earlier step.
  public void SaveAction(){history.Clear();}
  Snapshot Capture(){return new Snapshot{Power=(int[,])Power.Clone(),ZeroDayTargets=(bool[,])ZeroDayTargets.Clone(),PendingOverflowDraws=(int[])PendingOverflowDraws.Clone(),Rungs=(int[])Rungs.Clone(),Owners=(int[])RungOwners.Clone(),Riders=(int[])RungRiders.Clone(),Hands=Hands.Select(h=>new List<Card>(h)).ToArray(),BufferInjectLocked=BufferInjectLocked.Select(h=>new List<bool>(h)).ToArray(),Hidden=new List<Secret>(Hidden),Random=random};}
  public bool CanUndo {get{return Phase<2&&Winner==-1&&history.Count>0;}}
  public int UndoSteps {get{return history.Count;}}
  public bool Undo(){if(!CanUndo)return false;var snapshot=history[history.Count-1];history.RemoveAt(history.Count-1);Power=(int[,])snapshot.Power.Clone();ZeroDayTargets=(bool[,])snapshot.ZeroDayTargets.Clone();PendingOverflowDraws=(int[])snapshot.PendingOverflowDraws.Clone();Rungs=(int[])snapshot.Rungs.Clone();RungOwners=(int[])snapshot.Owners.Clone();RungRiders=(int[])snapshot.Riders.Clone();Hands=snapshot.Hands.Select(h=>new List<Card>(h)).ToArray();for(int p=0;p<2;p++)BufferInjectLocked[p]=new List<bool>(snapshot.BufferInjectLocked[p]);Hidden=new List<Secret>(snapshot.Hidden);random=snapshot.Random;return true;}
  public bool CanPlay(int owner,int index,int target){return CanPlay(owner,index,target,false);}
  public bool CanPlay(int owner,int index,int target,bool useInject){
   if(Winner!=-1||Phase>=2||owner!=Actor||index<0||index>=Hands[owner].Count)return false;
   if(useInject&&IsBufferInjectLocked(owner,index))return false;
   Card c=useInject?Card.Inject:Hands[owner][index];
   if(c==Card.Inject)return target>=0&&target<3&&Health[owner,target]>0;
   if(c==Card.ZeroDay){if(target<0||target>=6)return false;int targetOwner=ZeroDayTargetOwner(owner,target),channel=ZeroDayTargetChannel(target);return Health[targetOwner,channel]>0;}
   if(c==Card.Firewall)return target>=0&&target<3;
   if(c==Card.Reroute){if(target<0||target>=18)return false;int slot=Slot(target);if(Rungs[slot/2]==-1)return true;return Rungs[slot/2]==slot%2&&Color(target)==0;}
   return true;
  }
  public bool Play(int owner,int index,int target){return Play(owner,index,target,false);}
  public bool Play(int owner,int index,int target,bool useInject){if(!CanPlay(owner,index,target,useInject))return false;SyncBufferLocks(owner);history.Add(Capture());Card c=useInject?Card.Inject:Hands[owner][index];Hands[owner].RemoveAt(index);BufferInjectLocked[owner].RemoveAt(index);
   // Buffer draws immediately and locks that card's Inject conversion for this turn. Overflow schedules next-round draws.
   if(c==Card.Overflow){Hidden.Add(new Secret(owner,c,target));int discarded=Hands[owner].Count;Hands[owner].Clear();BufferInjectLocked[owner].Clear();PendingOverflowDraws[owner]+=discarded+1;history.Clear();return true;}
   if(Cards.Enhanced(c))Hidden.Add(new Secret(owner,c,target));
   else if(c==Card.Inject)Power[owner,target]++;
   else if(c==Card.Reroute){int slot=Slot(target),row=slot/2,color=Color(target);if(Rungs[row]!=-1)LastRemovedRider=RungRiders[row];Rungs[row]=Rungs[row]==-1?slot%2:-1;RungOwners[row]=Rungs[row]<0?-1:owner;RungRiders[row]=Rungs[row]<0?-1:color==Mine?owner:color==Theirs?1-owner:-1;}
   else {Draw(owner,1,true);history.Clear();}return true;
  }
  public void EndAction(){if(Winner!=-1||Phase>=2)return;int owner=Actor;for(int i=0;i<BufferInjectLocked[owner].Count;i++)BufferInjectLocked[owner][i]=false;Phase++;if(Phase==1)SaveAction();}
  public Packet Route(int owner,int start){var p=new Packet{Owner=owner,Start=start,Power=Power[owner,start],Initial=Power[owner,start],ZeroDay=ZeroDayTargets[owner,start]};int lane=start;
   p.Cells.Add(new Cell(owner==0?3:-1,lane));
   for(int k=0;k<3;k++){int row=owner==0?2-k:k;p.Cells.Add(new Cell(row,lane));int edge=Rungs[row];if(edge>=0&&(RungRiders[row]<0||RungRiders[row]==owner)&&(lane==edge||lane==edge+1)){lane=lane==edge?edge+1:edge;p.Cells.Add(new Cell(row,lane));}}
   p.Cells.Add(new Cell(owner==0?-1:3,lane));p.End=lane;return p;
  }
  public bool Touch(Packet a,Packet b){return a.Cells.Any(c=>b.Cells.Any(d=>c.Row==d.Row&&c.Lane==d.Lane));}
  public Resolution Resolve(){var r=new Resolution{Before=(int[,])Health.Clone()};
   foreach(var s in Hidden){r.Revealed.Add(s);r.Events.Add((s.Owner==0?"나":"상대")+" · "+Cards.Names[(int)s.Card]+" 공개");if(s.Card==Card.ZeroDay){int targetOwner=ZeroDayTargetOwner(s.Owner,s.Target),channel=ZeroDayTargetChannel(s.Target);ZeroDayTargets[targetOwner,channel]=true;r.Events.Add("제로데이 적용 · "+(targetOwner==0?"나":"상대")+" CH "+(channel+1));}else if(s.Card==Card.Firewall)Walls[s.Target]=true;}Hidden.Clear();
   // 11-28 사용자 "방화벽은 설치한곳만 되야하는거 아님?" → 1번(설치한 채널만): 방화벽 채널에서 출발하거나 그 채널 서버에 도착하는 패킷만 양쪽 모두 소멸. 사다리로 지나가기만 하면 통과
   for(int p=0;p<2;p++)for(int c=0;c<3;c++)if(Power[p,c]>0){var shot=Route(p,c);if(Walls[shot.Start]||Walls[shot.End]){shot.Blocked=true;shot.Power=0;r.Events.Add("방화벽 · 패킷 소멸");}r.Packets.Add(shot);}
   foreach(var a in r.Packets.Where(p=>p.Owner==0))foreach(var b in r.Packets.Where(p=>p.Owner==1)){if(a.Power<=0||b.Power<=0||!Touch(a,b))continue;
    if(a.ZeroDay||b.ZeroDay){a.Power=0;b.Power=0;r.Events.Add("제로데이 · 양쪽 공격 상쇄");}
    else {int n=Math.Min(a.Power,b.Power);a.Power-=n;b.Power-=n;r.Events.Add("공격 상쇄 · "+n);}}
   // All impacts are adjudicated before victory, so neither side wins by iteration order.
   var damage=new int[2,3];foreach(var p in r.Packets){if(p.Power<=0)continue;int target=1-p.Owner;AccumulateHit(target,p.End,p.Power,r,damage);}
   for(int owner=0;owner<2;owner++)for(int channel=0;channel<3;channel++)Health[owner,channel]=Math.Max(0,r.Before[owner,channel]-damage[owner,channel]);
   Array.Clear(Power,0,Power.Length);Array.Clear(ZeroDayTargets,0,ZeroDayTargets.Length);
   bool mine=Alive(0)>0,theirs=Alive(1)>0;Winner=!mine&&!theirs?-2:!theirs?0:!mine?1:-1;Phase=2;return r;
  }
  void AccumulateHit(int owner,int channel,int amount,Resolution r,int[,] damage){if(r.Before[owner,channel]<=0)return;damage[owner,channel]+=amount;r.Events.Add((owner==0?"내":"상대")+" 서버 "+(channel+1)+" · 피해 "+amount);}
  public int Alive(int player){int n=0;for(int c=0;c<3;c++)if(Health[player,c]>0)n++;return n;}
  public int NextRoundDrawCount(int player){return 2+PendingOverflowDraws[player];}
  public void NextRound(){if(Winner!=-1)return;if(Phase!=2)throw new InvalidOperationException("Resolve before next round");Round++;Attacker=1-Attacker;Phase=0;Array.Clear(Walls,0,3);for(int p=0;p<2;p++){int count=NextRoundDrawCount(p);PendingOverflowDraws[p]=0;Draw(p,count);}SaveAction();}
  // Evaluate only the public board. Since v1.1 (user 11-22) every placed card is public, including the
  // opponent's security cards; the opponent's hand is still absent. Resolving these copies uses the same
  // collision, Zero-Day, firewall and splash rules as play, without touching RNG.
  Battle BotView(){
   var b=new Battle(1,Attacker){Phase=Phase,Round=Round,Winner=Winner};
   b.Health=(int[,])Health.Clone();b.Power=(int[,])Power.Clone();b.ZeroDayTargets=(bool[,])ZeroDayTargets.Clone();b.PendingOverflowDraws=(int[])PendingOverflowDraws.Clone();b.Walls=(bool[])Walls.Clone();
   b.Rungs=(int[])Rungs.Clone();b.RungOwners=(int[])RungOwners.Clone();b.RungRiders=(int[])RungRiders.Clone();
   b.Hands[0].Clear();b.Hands[1]=new List<Card>(Hands[1]);
   b.Hidden=new List<Secret>(Hidden);return b;
  }
  static float Outcome(Battle view){
   var result=view.Resolve();float score=0;
   for(int lane=0;lane<3;lane++){
    if(result.Before[0,lane]>0&&view.Health[0,lane]==0)score+=35;
    if(result.Before[1,lane]>0&&view.Health[1,lane]==0)score-=40;
    score+=(result.Before[0,lane]-view.Health[0,lane])*2;
    score-=(result.Before[1,lane]-view.Health[1,lane])*2;
   }
   if(view.Winner==1)score+=180;else if(view.Winner==0)score-=220;
   return score;
  }
  // Weight of the 'defender blocks each path with 1' assumption on the bot's attack turn.
  // Above .5 a stacked packet beats a second lone packet; below 1 a lone packet keeps some value.
  public const float BlockBelief=2f/3;
  float BotValue(int index,int target,bool useInject=false){
   var open=BotView();if(index>=0)open.Play(1,index,target,useInject);
   if(Phase!=0)return Outcome(open);
   var blocked=BotView();if(index>=0)blocked.Play(1,index,target,useInject);
   for(int lane=0;lane<3;lane++)if(blocked.Power[1,lane]>0)blocked.Power[1,lane]--;
   return (1-BlockBelief)*Outcome(open)+BlockBelief*Outcome(blocked);
  }
  // Board setup for the bot (user 11-22: "내가 아무것도 안하고 턴 넘기면 상대도 아무것도 안하는 느낌"): bot lanes whose
  // packet would reach a live player server, minus player lanes whose packet would reach a live bot server.
  // Lets the bot lay rungs (color bridges) for the next round when it has nothing to fire.
  public const float SetupWeight=3,LastAttackCost=4,CycleBonus=1;
  static float Setup(Battle v){float s=0;for(int lane=0;lane<3;lane++){if(v.Health[1,lane]>0&&v.Health[0,v.Route(1,lane).End]>0)s++;if(v.Health[0,lane]>0&&v.Health[1,v.Route(0,lane).End]>0)s--;}return s;}
  public bool ChooseBot(out int index,out int target){bool ignored;return ChooseBotCore(out index,out target,false,out ignored);}
  public bool ChooseBot(out int index,out int target,out bool useInject){return ChooseBotCore(out index,out target,true,out useInject);}
  bool ChooseBotCore(out int index,out int target,bool allowInject,out bool useInject){
   index=-1;target=0;useInject=false;if(Actor!=1||Phase>=2||Winner!=-1)return false;
   float before=BotValue(-1,0),best=0;bool clogged=Hands[1].Count>=4&&!Hands[1].Any(h=>h==Card.Inject||h==Card.ZeroDay);var choices=new List<int[]>();
   for(int i=0;i<Hands[1].Count;i++){
    Card original=Hands[1][i];int modes=allowInject&&original!=Card.Inject&&!IsBufferInjectLocked(1,i)?2:1;
    for(int m=0;m<modes;m++){
     bool inject=m==1;Card card=inject?Card.Inject:original;int count=card==Card.Reroute?18:card==Card.ZeroDay?6:(card==Card.Buffer||card==Card.Overflow?1:3);
     for(int t=0;t<count;t++){
      if(!CanPlay(1,i,t,inject))continue;float score;
      if(card==Card.Buffer){
       int slots=Math.Max(0,5-(Hands[1].Count-1));
       score=slots>0?.05f:-.5f;
      }else if(card==Card.Overflow){
       int discard=Math.Max(0,Hands[1].Count-1),future=Math.Min(5,NextRoundDrawCount(1)+discard+1);
       score=future>discard?.05f:-.5f;
      }else{
       score=BotValue(i,t,inject)-before-(Cards.Enhanced(card)?.65f:.2f);
       if(card==Card.Reroute){var v=BotView();float s0=Setup(v);v.Play(1,i,t,inject);score+=SetupWeight*(Setup(v)-s0);}
       // Keep the old hand-clog incentive for the unique-effect route/wall choices only.
       if(!inject&&clogged&&(card==Card.Reroute||card==Card.Firewall)&&score>=-.66f)score+=CycleBonus;
       // Reserve a final ZERO-DAY for its channel-collision defense; basic Inject conversions remain freely available.
       if(!inject&&card==Card.ZeroDay&&Hands[1].Count(h=>h==Card.ZeroDay)==1)score-=LastAttackCost;
      }
      if(score>best+.001f){best=score;choices.Clear();choices.Add(new[]{i,t,inject?1:0});}
      else if(score>0&&Math.Abs(score-best)<.001f)choices.Add(new[]{i,t,inject?1:0});
     }
    }
   }
   if(choices.Count==0)return false;var pick=choices[Next(choices.Count)];index=pick[0];target=pick[1];useInject=pick[2]!=0;return true;
  }
 }
}
