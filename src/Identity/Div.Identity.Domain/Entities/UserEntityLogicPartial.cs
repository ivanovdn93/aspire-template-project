namespace Div.Identity.Domain.Entities;

public partial class UserEntity
{
   public bool IsCanChangePassword()
   {
      return EmailVerified && Enabled && Email != null;
   }
}
