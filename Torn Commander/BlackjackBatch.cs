using System.Text.Json;
namespace TornCommander;
public sealed class BlackjackBatch{
 public string Profile{get;set;}="";public int Owner{get;set;}public int Limit{get;set;}public int StartTokens{get;set;}
 public decimal BaseBet{get;set;}public decimal MaxBet{get;set;}public decimal Percent{get;set;}public decimal StopLoss{get;set;}public decimal Target{get;set;}
 public decimal StartWallet{get;set;}public decimal LastWallet{get;set;}public int Completed{get;set;}public decimal Staked{get;set;}public decimal Won{get;set;}
 public bool StopRequested{get;set;}public bool Pending{get;set;}public decimal PendingBet{get;set;}public DateTime PendingAt{get;set;}public string LastDecision{get;set;}="";
 public List<string> Known{get;set;}=new();public string Status{get;set;}="Paused";public string Note{get;set;}="";public DateTime? EndedUtc{get;set;}
 public decimal Net=>Won-Staked;
}
public static class BlackjackPolicy{
 public static decimal Stake(BlackjackBatch b,decimal wallet){
  if(b.BaseBet<1||decimal.Truncate(b.BaseBet)!=b.BaseBet||decimal.Truncate(b.MaxBet)!=b.MaxBet||b.MaxBet<b.BaseBet||b.MaxBet>100000000||b.Percent<0||b.Percent>5||wallet<0)throw new InvalidDataException("Choose base/max bets from $1–$100m and 0–5% bankroll (0 = fixed stake).");
  return Math.Min(wallet,b.Percent==0?b.BaseBet:Math.Clamp(decimal.Floor(wallet*b.Percent/100),b.BaseBet,b.MaxBet));
 }
 public static string Move(int[] cards,int dealer){
  if(cards.Length is <2 or >6||cards.Any(x=>x<2||x>11)||dealer is <2 or >11)throw new InvalidDataException("Unreadable Blackjack cards.");
  int total=cards.Sum(),aces=cards.Count(x=>x==11);while(total>21&&aces>0){total-=10;aces--;}
  if(total>=21||cards.Length==6)return "stand";
  // Hit/stand only: no insurance, split, surrender or extra double-down wager.
  if(aces>0)return total>=19||total==18&&dealer<=8?"stand":"hit";
  return total>=17||total>=13&&dealer<=6||total==12&&dealer>=4&&dealer<=6?"stand":"hit";
 }
 public static List<(string Id,decimal Bet,decimal Won)> Receipts(string json){
  using var d=JsonDocument.Parse(json);var result=new List<(string,decimal,decimal)>();
  decimal? started=null;
  // Torn returns newest first. A result's stake comes from its preceding start log;
  // the actual Blackjack schema differs from Slots (bet / winnings / losses).
  foreach(var row in d.RootElement.GetProperty("log").EnumerateArray().Reverse()){
   string title=row.GetProperty("details").GetProperty("title").GetString()??"";var data=row.GetProperty("data");
   if(title.Equals("Casino blackjack start",StringComparison.OrdinalIgnoreCase)){started=data.GetProperty("bet").GetDecimal();if(started<=0||started>100000000)throw new InvalidDataException("Invalid Blackjack start stake.");continue;}
   bool win=title.Equals("Casino blackjack win",StringComparison.OrdinalIgnoreCase),lose=title.Equals("Casino blackjack lose",StringComparison.OrdinalIgnoreCase),draw=title.Equals("Casino blackjack draw",StringComparison.OrdinalIgnoreCase);
   if(!win&&!lose&&!draw)continue;if(started==null)continue;
   decimal bet=started.Value,won=win?data.GetProperty("winnings").GetDecimal():draw?bet:0;
   if(lose&&data.GetProperty("losses").GetDecimal()!=bet)throw new InvalidDataException("Blackjack loss does not match its preceding stake.");
   if(won<0||won>1000000000000m)throw new InvalidDataException("Invalid Blackjack receipt amounts.");result.Add((row.GetProperty("id").GetString()??throw new InvalidDataException("Missing receipt ID."),bet,won));started=null;
  }return result;
 }
}
