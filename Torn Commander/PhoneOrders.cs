using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace TornCommander;
public sealed record PhonePair(string Url,string Auth,string Key,int Owner,string Access){
 public void Validate(){
  if(!Uri.TryCreate(Url,UriKind.Absolute,out var u)||u.Scheme!="https"||u.UserInfo!=""||u.Query!=""||u.Fragment!=""||u.AbsolutePath!="/"||u.IsLoopback)throw new InvalidDataException("Use the deployed relay HTTPS origin, without a path or query.");
  if(Owner<=0||Convert.FromBase64String(Auth).Length!=32||Convert.FromBase64String(Key).Length!=32||Convert.FromBase64String(Access).Length!=32)throw new InvalidDataException("Invalid pairing. Create a new pair in Commander.");
 }
}
public sealed record PhoneOrder(string Id,int Owner,int Target,int Count,long Pay,string Reference,DateTime CreatedUtc,DateTime ExpiresUtc,bool Joined){
 public void Validate(int owner,DateTime now){
  if(!Guid.TryParseExact(Id,"N",out _)||Owner!=owner||Target<=0||Target==owner||Count is <1 or >1000||Pay is <0 or >1000000000||Reference.Length>80||Reference.Any(char.IsControl)||!Joined||CreatedUtc>now.AddMinutes(2)||CreatedUtc<now.AddHours(-1)||ExpiresUtc<=now||ExpiresUtc>CreatedUtc.AddHours(1)||ExpiresUtc<=CreatedUtc)throw new InvalidDataException("Phone order is expired, invalid, or belongs to another account.");
 }
}
public sealed record PhoneEnvelope(string Id,string Iv,string Data);
public static class PhoneCrypto{
 public static PhoneEnvelope Seal(PhonePair p,PhoneOrder o){
  var iv=RandomNumberGenerator.GetBytes(12);var bytes=JsonSerializer.SerializeToUtf8Bytes(o);var cipher=new byte[bytes.Length];var tag=new byte[16];
  using var aes=new AesGcm(Convert.FromBase64String(p.Key),16);aes.Encrypt(iv,bytes,cipher,tag,Encoding.UTF8.GetBytes(o.Id));
  return new(o.Id,Convert.ToBase64String(iv),Convert.ToBase64String(cipher.Concat(tag).ToArray()));
 }
 public static PhoneOrder Open(PhonePair p,PhoneEnvelope e,DateTime now){
  if(e.Data.Length>8192)throw new InvalidDataException("Oversized phone order.");
  var bytes=Convert.FromBase64String(e.Data);if(bytes.Length<17)throw new InvalidDataException("Invalid phone order.");var plain=new byte[bytes.Length-16];
  using var aes=new AesGcm(Convert.FromBase64String(p.Key),16);aes.Decrypt(Convert.FromBase64String(e.Iv),bytes.AsSpan(0,plain.Length),bytes.AsSpan(plain.Length),plain,Encoding.UTF8.GetBytes(e.Id));
  var o=JsonSerializer.Deserialize<PhoneOrder>(plain)??throw new InvalidDataException("Empty phone order.");if(o.Id!=e.Id)throw new InvalidDataException("Phone order ID differs.");o.Validate(p.Owner,now);return o;
 }
}
