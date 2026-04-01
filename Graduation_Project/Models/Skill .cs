using GraduationProject.Models.Common;

namespace GraduationProject.Models
{
    public class Skill : BaseEntity
    {
        public string Name { get; set; } = string.Empty;

        public ICollection<StudentSkill> StudentSkills { get; set; } = new List<StudentSkill>();
    }
}