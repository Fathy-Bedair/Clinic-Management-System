using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clinic_Management_System.DataAccess.EntityConfigurations
{
    public class ApplicationUserOTPEntityTypeConfiguration : IEntityTypeConfiguration<ApplicationUserOTP>
    {
        public void Configure(EntityTypeBuilder<ApplicationUserOTP> builder)
        {
            builder.HasKey(a => a.Id);
            builder.Property(a => a.OTP).IsRequired();
            builder.HasOne(a => a.ApplicationUser)
                   .WithMany(u => u.OTPs)
                   .HasForeignKey(a => a.ApplicationUserId);
        }
    }
}
