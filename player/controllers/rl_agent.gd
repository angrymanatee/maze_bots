extends AIController3D

var _get_obs: Callable
var _pop_reward: Callable
var last_action: Dictionary = {}


func init_bridge(get_obs: Callable, pop_reward: Callable) -> void:
	_get_obs = get_obs
	_pop_reward = pop_reward


func get_obs() -> Dictionary:
	return _get_obs.call()


func get_obs_space() -> Dictionary:
	var obs = get_obs()
	var space = {}
	for key in obs.keys():
		space[key] = {"size": [len(obs[key])], "space": "box"}
	return space


func get_reward() -> float:
	return _pop_reward.call()


func get_action_space() -> Dictionary:
	return {
		"direction": {"size": 2, "action_type": "continuous"},
	}


func set_action(action) -> void:
	last_action = action


func get_last_action() -> Dictionary:
	return last_action
