## Skill System Read me

# Summary

The Skill system operates unlike msot systems where it stores most of its variables in the mind of the user and not the body, this is done to ensure that skill are not lost while character integrity is maintaned.

Skills are added removed and maipulated on the server side always using the functions:
- tryAdjustSkillLevel
- trySetSkillLevel
- ensureSetSkillLevel
- ensureAdjustSkillLevel
These functions have an override for the batch setting of skills, this is generally not recommended unless one understands how the skill system works in its entirety.

# Command Skill

The command skill applies an AOE effect, this is slated for a rework as currently changing the values is tied to the mobbase body and not the mind and the body is the source of the AOE, while skills are stored else where. This will be refactored in the future.