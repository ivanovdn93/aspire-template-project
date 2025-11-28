using System.Security.Cryptography;

namespace Div.Identity.Application.Services.Crypto
{
    public sealed class CryptoRandomService : ICryptoRandomService
    {
        private readonly RandomNumberGenerator _rng = RandomNumberGenerator.Create();

        public int GetRandomInt32(int minValue, int maxValue)
        {
            if (minValue >= maxValue)
                throw new ArgumentException("Max value must be greater than min value");

            return RandomNumberGenerator.GetInt32(minValue, maxValue);
        }

        public byte[] GetRandomBytes(int count)
        {
            if (count is <= 0 or > 100_000)
                throw new ArgumentException("GetRandomBytes uncorrect arguments");

            var bytes = new byte[count];
            _rng.GetBytes(bytes);
            return bytes;
        }
    }
}
