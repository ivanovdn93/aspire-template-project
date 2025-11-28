namespace Div.Identity.Application.Services.Crypto;

public interface ICryptoRandomService
{
    int GetRandomInt32(int minValue, int maxValue);
    
    byte[] GetRandomBytes(int count);
}