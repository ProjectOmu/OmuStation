crewlet-name = {$name}let
crewlet-description = Aww, it's like a stupid little {$name}!

crewlet-examine-likes = {CAPITALIZE(SUBJECT($crewlet))} {CONJUGATE-BASIC($crewlet, "seem", "seems")} to like you.
crewlet-examine-loves = {CAPITALIZE(SUBJECT($crewlet))} {CONJUGATE-BASIC($crewlet, "love", "loves")} you.
crewlet-examine-dislikes = {CAPITALIZE(SUBJECT($crewlet))} {CONJUGATE-BASIC($crewlet, "seem", "seems")} to dislike you.
crewlet-examine-hates = {CAPITALIZE(SUBJECT($crewlet))} {CONJUGATE-BASIC($crewlet, "hate", "hates")} you.

crewlet-abandoned = {CAPITALIZE(THE($crewlet))} doesn't want to follow you anymore.
crewlet-adopted = {CAPITALIZE(THE($crewlet))} seems to have taken a liking to you.
crewlet-pickpocket = {CAPITALIZE(THE($crewlet))} is tugging at your {$item}!

crewlet-looking = It's looking at you.
crewlet-stare = …
crewlet-form-tool = forms {INDEFINITE($tool)} {$tool} out of flesh!
crewlet-cast-fumble = mimics {$action}, but nothing happens.
crewlet-recognize-stare = stares at {$name}.
crewlet-recognize-self = looks down at {REFLEXIVE($crewlet)}.
crewlet-command-echo = {CAPITALIZE($command)}!
crewlet-recall = {$name}... where are you...
crewlet-dread = You feel a sense of dread.
crewlet-blood-wave = opens up, and a wave of blood spills forth!

crewlet-devour-start = {CAPITALIZE(THE($crewlet))} starts eating {THE($prey)}!
crewlet-devour = {CAPITALIZE(THE($crewlet))} devours {THE($prey)}!

crewlet-merge-start = {CAPITALIZE(THE($crewlet))} reaches into the anomaly!
crewlet-merge = {CAPITALIZE(THE($crewlet))} sinks into the anomaly!
crewlet-merged-anomaly-examine = [color=#c8323c]It looks disturbingly similar to {$name}.[/color]
crewlet-disguise-name = {$name}
crewlet-husk-map-name = Crewlet husk storage

crewlet-seed-start-user = You start pressing {THE($core)} into {THE($target)}.
crewlet-seed-start-target = {CAPITALIZE(THE($user))} is pressing {THE($core)} into you!
crewlet-seed = {CAPITALIZE(THE($core))} sinks into {THE($target)}!

crewlet-omen-warning = You feel like you've lost part of yourself.
crewlet-omen-warning-chat = [italic]{$message}[/italic]

entity-effect-guidebook-crewlet-gestation =
    { $chance ->
        [1] Grows
        *[other] grow
    } a small version of the metabolizer once {$dose}u builds up. It follows whoever injected that dose
